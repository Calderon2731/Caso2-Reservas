using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Reservas.Abstracciones;
using Reservas.Datos;
using Reservas.Flujo;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Cuenta/Ingresar";
        o.AccessDeniedPath = "/Cuenta/Denegado";
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
    });

builder.Services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddDatos();
builder.Services.AddFlujo();

var app = builder.Build();

// Usuarios de demostración
using (var alcance = app.Services.CreateScope())
{
    var claveAdmin = app.Configuration["Semilla:ClaveAdmin"];
    var claveEstudiante = app.Configuration["Semilla:ClaveEstudiante"];
    if (string.IsNullOrWhiteSpace(claveAdmin) || string.IsNullOrWhiteSpace(claveEstudiante))
        throw new InvalidOperationException("Faltan las claves de demostración en User Secrets (Semilla:ClaveAdmin y Semilla:ClaveEstudiante). Consulte el README.");

    var cuentas = alcance.ServiceProvider.GetRequiredService<IServicioCuentas>();
    cuentas.Registrar("admin@reservas.local", "Administrador", claveAdmin, RolUsuario.Admin);
    cuentas.Registrar("ana@reservas.local", "Ana Estudiante", claveEstudiante, RolUsuario.Estudiante);
    cuentas.Registrar("luis@reservas.local", "Luis Estudiante", claveEstudiante, RolUsuario.Estudiante);
}

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(name: "default", pattern: "{controller=Salas}/{action=Index}/{id?}");

app.Run();
