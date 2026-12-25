using Domain.DTOs;
using Domain.Enums;
using Domain.Models;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace BLL.Clients
{
    public class GeminiClient(ILogger<GeminiClient>? logger = null)
    {
        const string Model = "gemini-3.5-flash-lite";
        static readonly HttpClient _httpClient = new()
        {
            Timeout = TimeSpan.FromSeconds(15)
        };

        static readonly Lazy<string> _systemPrompt = new(() =>
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Prompts", "PriorityPrompt.txt")));

        static readonly Lazy<string> _supportPrompt = new(() =>
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Prompts", "SupportKnowledgeBase.txt")));

        const string SupportFallbackMessage =
            "Вибачте, зараз AI-асистент тимчасово недоступний. Будь ласка, спробуйте ще раз пізніше або зверніться до живого агента підтримки.";

        const long MaxInlineFileBytes = 15 * 1024 * 1024; // 15 MB

        public async Task<Priority> GetPriority(Ticket ticket, string apiKey)
        {
            if (ticket == null || string.IsNullOrWhiteSpace(apiKey))
            {
                logger?.LogWarning("GeminiClient.GetPriority skipped: ticket is null or Gemini:ApiKey is empty.");
                return Priority.Medium;
            }

            try
            {
                var firstMessage = ticket.Messages?.FirstOrDefault();
                var topic = ticket.Topic;

                var requestBody = new
                {
                    systemInstruction = new
                    {
                        parts = new[]
                        {
                            new { text = _systemPrompt.Value }
                        }
                    },
                    contents = new[]
                    {
                        new
                        {
                            role = "user",
                            parts = await BuildMessagePartsAsync($"Topic: {topic}\nFirstMessage: {firstMessage?.Content}", firstMessage?.FilePath)
                        }
                    },
                    generationConfig = new
                    {
                        temperature = 0,
                        maxOutputTokens = 64,
                        responseMimeType = "application/json",
                        responseSchema = new
                        {
                            type = "OBJECT",
                            properties = new
                            {
                                priority = new
                                {
                                    type = "STRING",
                                    @enum = new[] { "Spam", "Low", "Medium", "High" }
                                }
                            },
                            required = new[] { "priority" }
                        }
                    }
                };

                var text = await SendGenerateContentAsync(requestBody, apiKey, nameof(GetPriority));
                if (string.IsNullOrWhiteSpace(text))
                    return Priority.Medium;

                using var resultDoc = JsonDocument.Parse(text);
                if (!resultDoc.RootElement.TryGetProperty("priority", out var priorityElement))
                    return Priority.Medium;

                var priorityValue = priorityElement.GetString();
                return Enum.TryParse<Priority>(priorityValue, ignoreCase: true, out var priority)
                    ? priority
                    : Priority.Medium;
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "GeminiClient.GetPriority failed.");
                return Priority.Medium;
            }
        }
        public async Task<MessageDto> GetSupportReply(Ticket ticket, string apiKey)
        {
            if (ticket == null || string.IsNullOrWhiteSpace(apiKey))
            {
                logger?.LogWarning("GeminiClient.GetSupportReply skipped: ticket is null or Gemini:ApiKey is empty.");
                return new MessageDto { Content = SupportFallbackMessage };
            }

            try
            {
                var contextPrefix = $"Topic: {ticket.Topic}";

                var contents = new List<object>();
                var orderedMessages = (ticket.Messages ?? new List<Message>())
                    .Where(m => !string.IsNullOrWhiteSpace(m.Content) || !string.IsNullOrWhiteSpace(m.FilePath))
                    .OrderBy(m => m.SendedAt)
                    .ToList();

                if (orderedMessages.Count == 0)
                {
                    contents.Add(new
                    {
                        role = "user",
                        parts = new[] { new { text = contextPrefix } }
                    });
                }
                else
                {
                    for (int i = 0; i < orderedMessages.Count; i++)
                    {
                        var msg = orderedMessages[i];
                        var role = msg.SenderId == ticket.UserId ? "user" : "model";
                        var text = i == 0 && role == "user"
                            ? $"{contextPrefix}\n\n{msg.Content}"
                            : msg.Content;

                        contents.Add(new
                        {
                            role,
                            parts = await BuildMessagePartsAsync(text, msg.FilePath)
                        });
                    }
                }

                var requestBody = new
                {
                    systemInstruction = new
                    {
                        parts = new[]
                        {
                            new { text = _supportPrompt.Value }
                        }
                    },
                    contents,
                    generationConfig = new
                    {
                        temperature = 0.4,
                        maxOutputTokens = 1024
                    }
                };

                var reply = await SendGenerateContentAsync(requestBody, apiKey, nameof(GetSupportReply));
                return new MessageDto
                {
                    Content = string.IsNullOrWhiteSpace(reply) ? SupportFallbackMessage : reply.Trim()
                };
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "GeminiClient.GetSupportReply failed.");
                return new MessageDto { Content = SupportFallbackMessage };
            }
        }

        async Task<string?> SendGenerateContentAsync(object requestBody, string apiKey, string caller)
        {
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Model}:generateContent";
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(requestBody),
                    Encoding.UTF8,
                    "application/json")
            };
            request.Headers.Add("x-goog-api-key", apiKey);

            using var response = await _httpClient.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                logger?.LogWarning("Gemini API ({Caller}) returned {StatusCode}: {Body}", caller, (int)response.StatusCode, errorBody);
                return null;
            }

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);

            if (!doc.RootElement.TryGetProperty("candidates", out var candidates) ||
                candidates.GetArrayLength() == 0)
                return null;

            var candidate = candidates[0];
            if (!candidate.TryGetProperty("content", out var content) ||
                !content.TryGetProperty("parts", out var parts) ||
                parts.GetArrayLength() == 0)
                return null;

            return parts[0].GetProperty("text").GetString();
        }

        async Task<List<object>> BuildMessagePartsAsync(string? text, string? filePath)
        {
            var parts = new List<object>();

            if (!string.IsNullOrWhiteSpace(text))
            {
                parts.Add(new { text });
            }

            if (!string.IsNullOrWhiteSpace(filePath))
            {
                if (!File.Exists(filePath))
                {
                    logger?.LogWarning("Attachment file not found: {FilePath}", filePath);
                }
                else
                {
                    var mimeType = GetMimeType(filePath);
                    var fileInfo = new FileInfo(filePath);

                    if (mimeType == null)
                    {
                        logger?.LogWarning("Unsupported attachment type skipped: {FilePath}", filePath);
                    }
                    else if (fileInfo.Length > MaxInlineFileBytes)
                    {
                        logger?.LogWarning("Attachment exceeds inline limit ({Size} bytes) and was skipped: {FilePath}", fileInfo.Length, filePath);
                    }
                    else
                    {
                        var bytes = await File.ReadAllBytesAsync(filePath);
                        parts.Add(new
                        {
                            inline_data = new
                            {
                                mime_type = mimeType,
                                data = Convert.ToBase64String(bytes)
                            }
                        });
                    }
                }
            }

            if (parts.Count == 0)
            {
                parts.Add(new { text = string.Empty });
            }

            return parts;
        }

        static string? GetMimeType(string filePath)
        {
            return Path.GetExtension(filePath).ToLowerInvariant() switch
            {
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                ".heic" => "image/heic",
                ".heif" => "image/heif",
                ".pdf" => "application/pdf",
                ".txt" or ".log" => "text/plain",
                ".csv" => "text/csv",
                ".json" => "application/json",
                ".html" or ".htm" => "text/html",
                ".mp3" => "audio/mp3",
                ".wav" => "audio/wav",
                ".ogg" => "audio/ogg",
                ".mp4" => "video/mp4",
                ".webm" => "video/webm",
                _ => null
            };
        }
    }
}
