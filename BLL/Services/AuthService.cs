using AutoMapper;
using AutoMapper.Execution;
using BCrypt.Net;
using BLL.Interfaces;
using DAL.Repository;
using Domain.DTOs;
using Domain.Models;
using Domain.Roles;
using Google.Apis.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using Org.BouncyCastle.Crypto.Agreement.JPake;
using Org.BouncyCastle.Crypto.Generators;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ConstrainedExecution;
using System.Text;
using System.Threading.Tasks;
namespace BLL.Services
{
    public class AuthService(JwtService service, RefreshTokenRepository refreshTokenRepository, UserManager<User> userManager, 
        SignInManager<User> signInManager, EmailService emailService, IMapper mapper, IConfiguration configuration, 
        ILogger<AuthService> logger, IHttpContextAccessor httpContextAccessor)
    {

        // !!!
        public async Task<(bool success, string message, AuthResponse? response)> LoginAsync(LoginRequest login)
        {
            var user = await userManager.Users
                .Include(u => u.Subscription)
                .FirstOrDefaultAsync(u =>
                    u.NormalizedUserName == userManager.NormalizeName(login.EmailOrUserName) || 
                    u.NormalizedEmail == userManager.NormalizeEmail(login.EmailOrUserName));
            if (user == null)
            {
                logger.LogWarning("Login failed: user {EmailOrUserName} not found", login.EmailOrUserName);
                return (false, "User not found", null);
            }
            var res = await signInManager.CheckPasswordSignInAsync(user, login.Password, false);
            if (!res.Succeeded)
            {
                logger.LogWarning("Login failed: invalid password for user {UserId}", user.Id);
                return (false, "Invalid password", null);
            }
            var deviceId = GetOrCreateDeviceId();
            var ip = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
            if (user.AllowedDevices.Find(x => x == deviceId) == null)
            {
                if (user.HomeIP != ip)
                {
                    var token = await GetConfirmTokenAsync(user.Id);
                    var confirmationLink = $"https://cinema-frontend-black.vercel.app/confirm-email?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
                    var msg = $"<p>Follow the link to confirm your email again:</p>" +
                              $"<p><a href=\"{confirmationLink}\">Confirm Email</a></p>";
                    var email = configuration["Resend:FromEmail"];
                    var name = configuration["Resend:FromName"];
                    await emailService.SendEmailAsync(user.Email!, "Account confirmation", msg, email, name, null);
                    return (false, "It's not your household, you must confirm your account again, check your email", null);
                }
                user.AllowedDevices.Add(deviceId!);
                await userManager.UpdateAsync(user);
            }
            await signInManager.SignInAsync(user, login.RememberMe);
            var responce = await GetAuthResponceAsync(user, login.RememberMe);
            logger.LogInformation("User {UserId} logged in", user.Id);
            return (true, "Success", responce);
        }

        // !!!
        public async Task<(bool success, string message, AuthResponse? response)> GoogleAuth(ProviderAuthRequest request)
        {
            GoogleJsonWebSignature.Payload payload;
            try
            {
                var settings = new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new[] { configuration["ClientId"] }
                };
                payload = await GoogleJsonWebSignature.ValidateAsync(request.ProviderToken, settings);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Google token validation failed");
                return (false, $"Invalid Google token : {ex.Message}", null);
            }
            var user = await userManager.Users
                .Include(u => u.Subscription)
                .FirstOrDefaultAsync(u =>
                    u.NormalizedEmail == userManager.NormalizeEmail(payload.Email));
            if (user == null)
            {
                user = new User
                {
                    UserName = payload.Email.Split('@')[0],
                    Email = payload.Email,
                    EmailConfirmed = true
                };
                var deviceId = GetOrCreateDeviceId();
                var ip = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
                user.HomeIP = ip;
                if (!string.IsNullOrEmpty(deviceId)) user.AllowedDevices.Add(deviceId);
                var result = await userManager.CreateAsync(user);
                if (!result.Succeeded)
                {
                    var errors = result.Errors.Select(x => x.Description);
                    logger.LogWarning("Google user creation failed for {Email}: {Errors}", payload.Email, string.Join(", ", errors));
                    return (false, string.Join(", ", errors), null);
                }
                await userManager.AddToRoleAsync(user, Roles.User);
            }
            else
            {
                var deviceId = GetOrCreateDeviceId();
                var ip = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
                if (user.AllowedDevices.Find(x => x == deviceId) == null)
                {
                    if (user.HomeIP != ip)
                    {
                        var token = await GetConfirmTokenAsync(user.Id);
                        var confirmationLink = $"https://cinema-frontend-black.vercel.app/confirm-email?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
                        var msg = $"<p>Follow the link to confirm your email again:</p>" +
                                  $"<p><a href=\"{confirmationLink}\">Confirm Email</a></p>";
                        var email = configuration["Resend:FromEmail"];
                        var name = configuration["Resend:FromName"];
                        await emailService.SendEmailAsync(user.Email!, "Account confirmation", msg, email, name, null);
                        return (false, "It's not your household, you must confirm your account again, check your email", null);
                    }
                    user.AllowedDevices.Add(deviceId!);
                    await userManager.UpdateAsync(user);
                }
            }
            await signInManager.SignInAsync(user, true);
            var responce = await GetAuthResponceAsync(user);
            logger.LogInformation("User {UserId} authenticated via Google", user.Id);
            return (true, "Success", responce);
        }
        public async Task<(bool success, string message)> LogoutAsync(string token)
        {
            var tokenEntity = await refreshTokenRepository.GetRefreshAsync(token);
            if (tokenEntity == null)
            {
                logger.LogWarning("Logout failed: invalid refresh token");
                return (false, "Invalid refresh token");
            }
            if (tokenEntity.isRevoked && !tokenEntity.IsActive)
            {
                logger.LogWarning("Logout failed: refresh token already revoked for user {UserId}", tokenEntity.UserId);
                return (false, "Refresh token already revoked");
            }
            await refreshTokenRepository.RevokeAllAsync(tokenEntity.UserId);
            await refreshTokenRepository.SaveChangeAsync();
            await signInManager.SignOutAsync();
            logger.LogInformation("User {UserId} logged out", tokenEntity.UserId);
            return (true, "Success");
        }

        // !!!
        public async Task<(bool success, string message, AuthResponse? response)> RefreshTokenAsync(string token)
        {
            var refreshTokenEntity = await refreshTokenRepository.GetRefreshAsync(token);
            if (refreshTokenEntity == null || refreshTokenEntity.IsExpired || !refreshTokenEntity.IsActive)
            {
                logger.LogWarning("Token refresh failed: invalid or expired refresh token");
                return (false, "Invalid refresh token", null);
            }
            refreshTokenEntity.isRevoked = true;
            refreshTokenRepository.Update(refreshTokenEntity);
            await refreshTokenRepository.SaveChangeAsync();
            bool rememberMe = refreshTokenEntity.Expired > DateTime.UtcNow.AddDays(1);
            var response = await GetAuthResponceAsync(refreshTokenEntity.User, rememberMe);
            logger.LogInformation("Token refreshed for user {UserId}", refreshTokenEntity.UserId);
            return (true, "Token refreshed successfully", response);
        }
        public async Task<(bool success, string message)> RegisterAsync(RegisterRequest register)
        {
            var user = await userManager.FindByNameAsync(register.UserName);
            if (user != null) return (false, "User is already exist");
            user = await userManager.FindByEmailAsync(register.Email);
            if (user != null) return (false, "User is already exist");
            user = mapper.Map<User>(register); 
            var deviceId = GetOrCreateDeviceId();
            var ip = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
            user.HomeIP = ip;
            if (!string.IsNullOrEmpty(deviceId)) user.AllowedDevices.Add(deviceId);
            var res = await userManager.CreateAsync(user, register.Password);
            if (!res.Succeeded)
            {
                var errors = res.Errors.Select(x => x.Description);
                logger.LogWarning("Registration failed for {Email}: {Errors}", register.Email, string.Join(", ", errors));
                return (false, string.Join('\n', errors));
            }
            var token = await GetConfirmTokenAsync(user.Id);
            var confirmationLink = $"https://cinema-frontend-black.vercel.app/confirm-email?email={Uri.EscapeDataString(register.Email)}&token={Uri.EscapeDataString(token)}";
            var msg = $"<p>Follow the link to confirm your email:</p>" +
                      $"<p><a href=\"{confirmationLink}\">Confirm Email</a></p>";
            var email = configuration["Resend:FromEmail"];
            var name = configuration["Resend:FromName"];
            await emailService.SendEmailAsync(register.Email, "Account confirmation", msg, email, name, null);
            await userManager.AddToRoleAsync(user, Roles.User);
            logger.LogInformation("User {UserId} registered", user.Id);
            return (true, "Check your email");
        }
        async Task<AuthResponse> GetAuthResponceAsync(User user, bool rememberMe = false)
        {
            var jwttoken = await service.GetJwt(user);
            var refreshToken = service.GetRefresh(user);

            var refreshTokenEntity = new RefreshToken
            {
                UserId = user.Id,
                Token = refreshToken,
                Expired = rememberMe ? DateTime.UtcNow.AddDays(30) : DateTime.UtcNow.AddDays(1),
                Created = DateTime.UtcNow
            };

            await refreshTokenRepository.CreateAsync(refreshTokenEntity);
            await refreshTokenRepository.SaveChangeAsync();

            return new AuthResponse
            {
                UserName = user.UserName,
                Email = user.Email,
                AccessToken = jwttoken,
                RefreshToken = refreshToken,
                Expiration = DateTime.UtcNow.AddMinutes(15),
                Roles = (await userManager.GetRolesAsync(user)).ToList()
            };
        }
        public async Task<string?> GenereateTokenAsync(string email)
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user == null) return null;
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            return token;
        }
        public async Task<(bool success, string error)> ResetPasswordAsync(string email, string token, string newPassword)
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user == null)
            {
                logger.LogWarning("Password reset failed: user with email {Email} not found", email);
                return (false, "User not found");
            }
            var res = await userManager.ResetPasswordAsync(user, token, newPassword);
            if (!res.Succeeded)
            {
                var error = res.Errors.Select(x => x.Description);
                logger.LogWarning("Password reset failed for user {UserId}: {Errors}", user.Id, string.Join(", ", error));
                return (false, string.Join(", ", error));
            }
            await refreshTokenRepository.RevokeAllAsync(user.Id);
            await refreshTokenRepository.SaveChangeAsync();
            logger.LogInformation("Password reset succeeded for user {UserId}", user.Id);
            return (true, null);
        }
        public async Task<string> GetConfirmTokenAsync(string id)
        {
            var user = await userManager.FindByIdAsync(id);
            return await userManager.GenerateEmailConfirmationTokenAsync(user);
        }

        // !!!
        public async Task<(bool success, string error, AuthResponse? authResponse)> ConfirmEmailAsync(string email, string token)
        {
            var user = await userManager.Users
                .Include(u => u.Subscription)
                .FirstOrDefaultAsync(u =>
                    u.NormalizedEmail == userManager.NormalizeEmail(email));
            if (user == null)
            {
                logger.LogWarning("Email confirmation failed: user with email {Email} not found", email);
                return (false, "User not found", null);
            }
            var res = await userManager.ConfirmEmailAsync(user, token);
            if (!res.Succeeded && token.Contains(' '))
            {
                res = await userManager.ConfirmEmailAsync(user, token.Replace(' ', '+'));
            }
            if (!res.Succeeded)
            {
                var error = res.Errors.Select(x => x.Description);
                logger.LogWarning("Email confirmation failed for user {UserId}: {Errors}", user.Id, string.Join(", ", error));
                return (false, string.Join(", ", error), null);
            }
            await signInManager.SignInAsync(user, true);
            var responce = await GetAuthResponceAsync(user, true);
            logger.LogInformation("Email confirmed for user {UserId}", user.Id);
            return (true, null, responce);
        }

        private string? GetOrCreateDeviceId()
        {
            var httpContext = httpContextAccessor.HttpContext;
            if (httpContext == null) return null;

            var deviceId = httpContext.Request.Cookies["device_id"];
            if (string.IsNullOrEmpty(deviceId))
            {
                deviceId = Guid.NewGuid().ToString();
                httpContext.Response.Cookies.Append("device_id", deviceId, new CookieOptions
                {
                    HttpOnly = true,
                    Secure = true,
                    SameSite = SameSiteMode.Lax,
                    Expires = DateTimeOffset.UtcNow.AddYears(1)
                });
            }

            return deviceId;
        }
    }
}
