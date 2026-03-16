using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProyectoRecetas.Data;
var builder = WebApplication.CreateBuilder(args);

// --- SECCIÓN 1: REGISTRO DE SERVICIOS (builder.Services) ---

builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages(); // Necesario para Identity

// 1. Configurar la Base de Datos
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// 2. Configurar Identity (Registro/Login y Cookies)
builder.Services.AddDefaultIdentity<IdentityUser>(options => {
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequireDigit = false; // Para facilitar tus pruebas
    options.Password.RequiredLength = 4;
})
.AddRoles<IdentityRole>() // Para gestión de permisos
.AddEntityFrameworkStores<ApplicationDbContext>();

// 3. Gestión de Datos de Sesión 
builder.Services.AddSession(options => {
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build(); 

// --- SECCIÓN 2: CONFIGURACIÓN DEL PIPELINE (app.Use...) ---

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Recetas/Error"); // Gestión de errores
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles(); // Para que funcionen CSS, JS y las fotos que subas

app.UseRouting();

// 4. Autenticación y Sesión
app.UseAuthentication(); // Gestiona quién eres (Cookies)
app.UseAuthorization();  // Gestiona qué puedes hacer (Permisos)
app.UseSession();        // Habilita HttpContext.Session

// --- SECCIÓN 3: MAPEO DE RUTAS (app.Map...) ---

// Ruta por defecto (Punto: Rutas estáticas)
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Recetas}/{action=Index}/{id?}");

app.MapRazorPages(); // Necesario para las vistas de Identity (Login/Registro)
using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

    // 1. Crear el rol "Admin" si no existe
    if (!await roleManager.RoleExistsAsync("Admin"))
    {
        await roleManager.CreateAsync(new IdentityRole("Admin"));
    }

    // 2. Crear un usuario administrador por defecto
    var adminEmail = builder.Configuration["AdminUser:Email"];
    var adminPassword = builder.Configuration["AdminUser:Password"];

    var existingAdmin = await userManager.FindByEmailAsync(adminEmail);
    if (existingAdmin == null)
    {
        var user = new IdentityUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            EmailConfirmed = true
        };
        await userManager.CreateAsync(user, adminPassword); 
        await userManager.AddToRoleAsync(user, "Admin");
    }

}
app.Run();