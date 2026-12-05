using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;
using MoldeMVC_Core.Data;

namespace MoldeMVC_Core.Pruebas.Infraestructura
{
    // Los mismos servicios que registra Program.cs, con dos diferencias:
    // Identity usa una base en memoria (no se toca la base de SQL Server) y MongoDB usa una base temporal de pruebas.
    public static class ServiciosPrueba
    {
        private static readonly object _bloqueo = new();
        private static bool _convencionRegistrada;

        // Igual que Program.cs: los campos de Mongo van en camelCase (idSql, codigoIATA...)
        public static void RegistrarConvencionMongo()
        {
            lock (_bloqueo)
            {
                if (_convencionRegistrada) return;
                ConventionRegistry.Register("camelCase", new ConventionPack { new CamelCaseElementNameConvention() }, t => true);
                _convencionRegistrada = true;
            }
        }

        public static ServiceProvider Crear(IMongoDatabase? baseMongo)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDataProtection();
            services.AddSingleton<IWebHostEnvironment>(new EntornoWebFalso());

            string nombreIdentity = "Identity_Pruebas_" + Guid.NewGuid().ToString("N");
            services.AddDbContext<ApplicationDbContext>(o => o.UseInMemoryDatabase(nombreIdentity));

            // Misma configuración de Identity que Program.cs
            services.AddDefaultIdentity<IdentityUser>(options =>
            {
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredLength = 3;

                options.SignIn.RequireConfirmedAccount = false;
                options.User.RequireUniqueEmail = false;
            })
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>();
            services.TryAddTransient<IEmailSender, CorreoFalso>();

            // Validación de modelos (Data Annotations) y autorización, como en la aplicación
            services.AddControllersWithViews();
            services.AddRazorPages();
            services.AddAuthorization();

            if (baseMongo != null)
            {
                services.AddSingleton(baseMongo);
                services.AddSingleton<AerolineaMongoContext>();
            }

            return services.BuildServiceProvider();
        }
    }
}
