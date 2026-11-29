using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.MicrosoftAccount;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Utilitario.Roles;

var builder = WebApplication.CreateBuilder(args);

// SQL Server: solo Identity (usuarios y roles)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// MongoDB: datos de la aerolínea. Los campos de Mongo van en camelCase (idSql, codigoIATA...)
ConventionRegistry.Register("camelCase", new ConventionPack { new CamelCaseElementNameConvention() }, t => true);
BsonSerializer.RegisterSerializer(new FechaSerializer());

builder.Services.Configure<MongoDbSettings>(builder.Configuration.GetSection("MongoDb"));
builder.Services.AddSingleton<IMongoClient>(sp =>
{
    var settings = sp.GetRequiredService<IOptions<MongoDbSettings>>().Value;
    return new MongoClient(settings.ConnectionString);
});
builder.Services.AddSingleton(sp =>
{
    var settings = sp.GetRequiredService<IOptions<MongoDbSettings>>().Value;
    return sp.GetRequiredService<IMongoClient>().GetDatabase(settings.DatabaseName);
});
builder.Services.AddSingleton<AerolineaMongoContext>();

// Selección temporal de asientos y pasajeros (pantallas 8 a 10)
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(opciones =>
{
    opciones.IdleTimeout = TimeSpan.FromMinutes(30);
    opciones.Cookie.HttpOnly = true;
    opciones.Cookie.IsEssential = true;
});

builder.Services.AddControllersWithViews();

/*
    Se agrega el servicio de autenticación al proyecto.
    Esto permite que la aplicación pueda iniciar sesión usando
    proveedores externos, en este caso Microsoft.
*/
builder.Services.AddAuthentication()

    /*
        Se configura Microsoft como proveedor externo de autenticación.
        Esto permitirá que el usuario pueda iniciar sesión con una cuenta Microsoft.
    */
    .AddMicrosoftAccount(opciones =>
    {
        /*
            Se obtiene el ID de cliente desde el archivo appsettings.json.
            Este valor corresponde al "Id. de aplicación cliente"
            copiado desde Microsoft Entra ID.
        */
        opciones.ClientId = builder.Configuration["MicrosoftClientId"]!;

        /*
            Se obtiene el secreto del cliente desde el archivo appsettings.json.
            Este valor corresponde al "Valor" del secreto creado en Azure.
            No se debe colocar el Id. de secreto.
        */
        opciones.ClientSecret = builder.Configuration["MicrosoftSecretId"]!;
    })

    .AddGitHub(opciones =>
    {
        /*
            Se obtiene el Client ID desde el archivo appsettings.json.
            Este valor se copia de la OAuth App creada en GitHub.
        */
        opciones.ClientId = builder.Configuration["GitHubClientId"]!;

        /*
            Se obtiene el Client secret desde el archivo appsettings.json.
            Es el secreto generado con "Generate a new client secret".
        */
        opciones.ClientSecret = builder.Configuration["GitHubClientSecret"]!;

        /*
            Permiso para leer el correo de la cuenta, aunque el usuario
            lo tenga como privado en GitHub.
        */
        opciones.Scope.Add("user:email");
    });

/*
    Se configuran opciones adicionales para la cookie de autenticación.
    Identity usa cookies para mantener la sesión iniciada del usuario.
*/
builder.Services.PostConfigure<CookieAuthenticationOptions>(
    IdentityConstants.ApplicationScheme,
    opciones =>
    {

        opciones.LoginPath = "/Identity/Account/Login";
        opciones.AccessDeniedPath = "/Identity/Account/AccessDenied";
    });


//builder.Services.AddDefaultIdentity<IdentityUser>(options =>
//{
//    options.Password.RequiredLength = 8;
//    options.SignIn.RequireConfirmedAccount = false;
//    options.User.RequireUniqueEmail = true;
//})
//    .AddRoles<IdentityRole>()
//    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 3;

    options.SignIn.RequireConfirmedAccount = false;
    options.User.RequireUniqueEmail = false;
})
    .AddRoles<IdentityRole>() // Soporte de roles habilitado
    .AddEntityFrameworkStores<ApplicationDbContext>();

var app = builder.Build();


using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        await context.Database.MigrateAsync();
        await RolesUsuarios.InicializarAsync(services);
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Ocurrió un error al migrar la base de datos o inicializar los roles.");
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();
