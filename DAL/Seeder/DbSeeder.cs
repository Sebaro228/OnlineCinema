using DAL.Interfaces;
using Domain.Enums;
using Domain.Models;
using Domain.Roles;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DAL.Seeder
{
    public static class DbSeeder
    {
        public static async Task SeedRolesAsync(IServiceProvider provider)
        {
            var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
            if (!await roleManager.RoleExistsAsync(Roles.Admin)) await roleManager.CreateAsync(new IdentityRole(Roles.Admin));
            if (!await roleManager.RoleExistsAsync(Roles.User)) await roleManager.CreateAsync(new IdentityRole(Roles.User));
            if (!await roleManager.RoleExistsAsync(Roles.ContentManager)) await roleManager.CreateAsync(new IdentityRole(Roles.ContentManager));
            if (!await roleManager.RoleExistsAsync(Roles.SubscriptionManager)) await roleManager.CreateAsync(new IdentityRole(Roles.SubscriptionManager));
            if (!await roleManager.RoleExistsAsync(Roles.SupportAgent)) await roleManager.CreateAsync(new IdentityRole(Roles.SupportAgent));
        }
        public static async Task SeedStandartLevelAsync(IServiceProvider provider, IConfiguration configuration) 
        { 
            var tariffRepository = provider.GetRequiredService<IRepository<Tariff>>();
            var id = configuration["Stripe:Plans:Standart"];
            var title = "Standart";
            var description = "Базовий рівень підписки з обмеженим доступом до додаткових фільмів та функцій";
            var price = 10;
            var standart = await tariffRepository.GetAsync(id);
            if (standart == null)
            {
                standart = new Tariff
                {
                    Id = id,
                    Title = title,
                    Description = description,
                    Price = price
                };
                await tariffRepository.CreateAsync(standart);
                await tariffRepository.SaveChangeAsync();
            }
        }
        public static async Task SeedProLevelAsync(IServiceProvider provider, IConfiguration configuration)
        {
            var tariffRepository = provider.GetRequiredService<IRepository<Tariff>>();
            var id = configuration["Stripe:Plans:Pro"];
            var title = "Pro";
            var description = "Розширений рівень підписки з доступом до більшої кількості фільмів та додаткових функцій";
            var price = 20;
            var pro = await tariffRepository.GetAsync(id);
            if (pro == null)
            {
                pro = new Tariff
                {
                    Id = id,
                    Title = title,
                    Description = description,
                    Price = price
                };
                await tariffRepository.CreateAsync(pro);
                await tariffRepository.SaveChangeAsync();
            }
        }
        public static async Task SeedAdminUserAsync(IServiceProvider provider, IConfiguration configuration)
        {
            var userManager = provider.GetRequiredService<UserManager<User>>();
            var tariffRepository = provider.GetRequiredService<IRepository<Tariff>>();
            var email = "admin@coolcinema.me";
            var name = "cinema";
            var password = configuration["AdminPassword"];
            var tariff = await tariffRepository.GetAsync(configuration["Stripe:Plans:Pro"]); 
            var admin = await userManager.FindByEmailAsync(email);
            if (admin == null)
            {
                admin = new User
                {
                    Email = email,
                    UserName = name,
                    EmailConfirmed = true,
                    Subscription = new Subscription()
                    {
                        ExpiryDate = DateOnly.MaxValue,
                        Tariff = tariff
                    }
                };
                var res = await userManager.CreateAsync(admin, password);
                if (res.Succeeded)
                {
                    await userManager.AddToRoleAsync(admin, Roles.Admin);
                    await userManager.AddToRoleAsync(admin, Roles.ContentManager);
                    await userManager.AddToRoleAsync(admin, Roles.SubscriptionManager);
                }
            }
        }
    }
}
