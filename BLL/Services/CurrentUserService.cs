using BLL.Interfaces;
using Domain.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;

namespace BLL.Services
{
    public class CurrentUserService : ICurrentUserService
    {
        private readonly IHttpContextAccessor _contextAccessor;
        private readonly IService<User> _userService;
        private readonly UserManager<User> _userManager;

        public CurrentUserService(
            IHttpContextAccessor contextAccessor, 
            IService<User> userService,
            UserManager<User> userManager
        )
        {
            _contextAccessor = contextAccessor;
            _userService = userService;
            _userManager = userManager;
        }

        public async Task<User?> GetCurrentUserAsync()
        {
            ClaimsPrincipal? principal = _contextAccessor.HttpContext?.User;

            if (principal?.Identity?.IsAuthenticated != true)
                return null;

            string? userId = _userManager.GetUserId(principal);

            if (string.IsNullOrEmpty(userId))
                return null;

            return await _userService.GetAsync(userId);
        }
    }
}
