using BusTransport.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using BusTransport.Models;

var builder = WebApplication.CreateBuilder(args);

// ✅ Add DbContext with MySQL
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        new MySqlServerVersion(new Version(8, 0, 36)) // Match your MySQL version
    )
);

// ✅ Add MVC + Session + PasswordHasher
builder.Services.AddControllersWithViews();
builder.Services.AddSession();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

var app = builder.Build();

// ✅ Seed Data (Admin + Sample Trips)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
  

    if (!db.Users.Any(u => u.Email == "admin@bustransport.local"))
    {
        var admin = new User
        {
            Name = "Administrator",
            Email = "admin@bustransport.local",
            Role = "Admin"
        };
        admin.PasswordHash = hasher.HashPassword(admin, "Admin@123");
        db.Users.Add(admin);
    }

    if (!db.Trips.Any())
    {
        db.Trips.AddRange(new[]
        {
            new Trip { Origin = "Cebu City", Destination = "Mandaue", Schedule = DateTime.Now.AddHours(6), Fare = 80, AvailableSeats = 30 },
            new Trip { Origin = "Cebu City", Destination = "Lapu-Lapu", Schedule = DateTime.Now.AddHours(3), Fare = 120, AvailableSeats = 20 }
        });
    }

    db.SaveChanges();
}

// ✅ Middleware
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseSession();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);



app.Run();
