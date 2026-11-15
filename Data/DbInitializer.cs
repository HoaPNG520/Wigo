using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Wigo.Models;

namespace Wigo.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<User>>();
        var context = services.GetRequiredService<WigoDbContext>();

        await context.Database.MigrateAsync();

        string[] roles = ["FinanceLead", "Member", "Admin", "Sponsor"];
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        const string leadEmail = "lead@wigo.vn";
        var leadUser = await userManager.FindByEmailAsync(leadEmail);
        if (leadUser == null)
        {
            leadUser = new User
            {
                UserName = leadEmail,
                Email = leadEmail,
                FullName = "Phụ trách Tài chính WIGO",
                EmailConfirmed = true
            };
            var created = await userManager.CreateAsync(leadUser, "Wigo@2026");
            if (created.Succeeded)
                await userManager.AddToRoleAsync(leadUser, "FinanceLead");
        }

        if (!await context.Projects.AnyAsync())
        {
            context.Projects.Add(new Project
            {
                Name = "Trung thu cho em 2026",
                Description = "Chương trình thiện nguyện Trung thu cho thiếu nhi — Nhóm Nắng Ấm",
                Budget = 50_000_000m
            });
            await context.SaveChangesAsync();
        }
    }
}