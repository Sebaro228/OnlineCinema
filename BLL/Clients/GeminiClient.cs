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

        public async Task<Priority> GetPriority(Ticket ticket, string apiKey)
        {
            if (ticket == null || string.IsNullOrWhiteSpace(apiKey))
            {
                logger?.LogWarning("GeminiClient.GetPriority skipped: ticket is null or Gemini:ApiKey is empty.");
                return Priority.Medium;
            }

            try
            {
                var firstMessage = ticket.Messages?.FirstOrDefault()?.Content;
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
                            parts = new[]
                            {
                                new { text = $"Topic: {topic}\nFirstMessage: {firstMessage}" }
                            }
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
                    .Where(m => !string.IsNullOrWhiteSpace(m.Content))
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
                            parts = new[] { new { text } }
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
    }
}
