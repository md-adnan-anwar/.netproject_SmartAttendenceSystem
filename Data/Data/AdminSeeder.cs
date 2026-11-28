using Microsoft.AspNetCore.Identity;
using SmartAttendance.Models;

namespace SmartAttendance.Data
{
    public static class AdminSeeder
    {
        public static async Task SeedAdminAsync(
            UserManager<ApplicationUser> userManager,
            IConfiguration configuration)
        {
            string email = configuration["AdminSeed:Email"]
                ?? throw new InvalidOperationException(
                    "Admin email is missing from configuration.");

            string fullName = configuration["AdminSeed:FullName"]
                ?? throw new InvalidOperationException(
                    "Admin full name is missing from configuration.");

            // Check whether the Admin account already exists.
            var user = await userManager.FindByEmailAsync(email);

            // Create the account only if it does not exist.
            if (user == null)
            {
                string? password =
                    Environment.GetEnvironmentVariable(
                        "SMARTATTENDANCE_ADMIN_PASSWORD");

                if (string.IsNullOrWhiteSpace(password))
                {
                    throw new InvalidOperationException(
                        "Set the SMARTATTENDANCE_ADMIN_PASSWORD " +
                        "environment variable before creating the Admin account.");
                }

                user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    FullName = fullName
                };

                var createResult = await userManager.CreateAsync(
                    user,
                    password);

                if (!createResult.Succeeded)
                {
                    var errors = string.Join(
                        ", ",
                        createResult.Errors.Select(error => error.Description));

                    throw new InvalidOperationException(
                        $"Admin account creation failed: {errors}");
                }
            }

            // Ensure that the account has the Admin role.
            if (!await userManager.IsInRoleAsync(user, "Admin"))
            {
                var roleResult = await userManager.AddToRoleAsync(
                    user,
                    "Admin");

                if (!roleResult.Succeeded)
                {
                    var errors = string.Join(
                        ", ",
                        roleResult.Errors.Select(error => error.Description));

                    throw new InvalidOperationException(
                        $"Admin role assignment failed: {errors}");
                }
            }
        }
    }
}