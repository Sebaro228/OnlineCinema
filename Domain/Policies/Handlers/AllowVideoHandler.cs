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
        //потім виправиш це на роботу саме з моделлю тарифів так як тобі зручно, я закоментував щоб білд не падав
        private bool IsSuitableSubscription(string? subscription, Film resource) {
            //Enum.TryParse<SubscriptionLevel>(subscription, out var level);

            //return Enum.IsDefined(level) && level >= resource.RequiredSubscription;
            return true;
        }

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
            string? subscription = context.User
                .FindFirst("subscription")?.Value;

            string? expiryDate = context.User
                .FindFirst("expiryDate")?.Value;

            if (IsSuitableSubscription(subscription, resource) &&
                IsNotExpired(expiryDate, resource))
            {
                context.Succeed(requirement);
            }

            return Task.CompletedTask;
        }
    }
}
