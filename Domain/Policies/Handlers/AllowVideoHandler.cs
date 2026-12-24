using Domain.Enums;
using Domain.Models;
using Domain.Policies.Requirements;
using Microsoft.AspNetCore.Authorization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Policies.Handlers
{
    public class AllowVideoHandler 
        : AuthorizationHandler<AllowVideoRequirement, Film>
    {
        private bool IsSuitableSubscription(double price, Film resource)
            => price >= (resource.RequiredTariff?.Price ?? 0.0);

        private bool IsNotExpired(string? expiryDate, Film resource)
        {
            DateOnly.TryParse(expiryDate, out var date);
            return DateOnly.FromDateTime(DateTime.UtcNow) <= date;
        }

        protected override Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            AllowVideoRequirement requirement,
            Film resource)
        {
            double.TryParse(context.User
                .FindFirst("subscription")?.Value, out double price);

            string? expiryDate = context.User
                .FindFirst("expiryDate")?.Value;

            if (IsSuitableSubscription(price, resource) &&
                IsNotExpired(expiryDate, resource))
            {
                context.Succeed(requirement);
            }

            return Task.CompletedTask;
        }
    }
}
