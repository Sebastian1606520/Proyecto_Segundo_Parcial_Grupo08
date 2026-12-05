using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Utilitario.Roles;

namespace MoldeMVC_Core.Pruebas.Infraestructura
{
    // Usuarios iniciales que crea RolesUsuarios.InicializarAsync (los mismos de la aplicación)
    public static class Usuarios
    {
        public const string Superusuario = "SuperUsuario";
        public const string Administrador = "Administrador";
        public const string Counter = "Counter01";
        public const string Pasajero = "Pasajero01";
        public const string CorreoPasajero = "pasajero@aerolineavip.ec";
        public const string ClavePasajero = "Pasajero123!";

        // Segundo cliente, creado solo para las pruebas de reservas ajenas
        public const string OtroPasajero = "PasajeroPrueba02";
    }

    // Base común: Identity en memoria con los roles, permisos y usuarios reales de la aplicación
    public abstract class EntornoBase : IAsyncLifetime
    {
        private readonly List<IServiceScope> _ambitos = new();
        public ServiceProvider Servicios { get; protected set; } = null!;

        protected async Task PrepararIdentityAsync()
        {
            using var ambito = Servicios.CreateScope();
            await RolesUsuarios.InicializarAsync(ambito.ServiceProvider);

            var userManager = ambito.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var otro = new IdentityUser { UserName = Usuarios.OtroPasajero, Email = "pasajero02@pruebas.ec", EmailConfirmed = true };
            await userManager.CreateAsync(otro, "Pasajero123!");
            await userManager.AddToRoleAsync(otro, RolesUsuarios.Pasajero);
        }

        public abstract Task InitializeAsync();

        public virtual async Task DisposeAsync()
        {
            List<IServiceScope> ambitos;
            lock (_ambitos) ambitos = _ambitos.ToList();
            foreach (var ambito in ambitos)
            {
                if (ambito is IAsyncDisposable asincrono) await asincrono.DisposeAsync();
                else ambito.Dispose();
            }
            if (Servicios != null) await Servicios.DisposeAsync();
        }

        public IServiceProvider NuevoAmbito()
        {
            var ambito = Servicios.CreateScope();
            lock (_ambitos) _ambitos.Add(ambito);
            return ambito.ServiceProvider;
        }

        public async Task<string> IdUsuarioAsync(string nombreUsuario)
        {
            var userManager = NuevoAmbito().GetRequiredService<UserManager<IdentityUser>>();
            var usuario = await userManager.FindByNameAsync(nombreUsuario);
            return usuario!.Id;
        }

        // Usuario con sus claims de rol, como queda después de iniciar sesión (null = visitante anónimo)
        public async Task<ClaimsPrincipal> PrincipalAsync(string? nombreUsuario, IServiceProvider? servicios = null)
        {
            if (nombreUsuario == null) return new ClaimsPrincipal(new ClaimsIdentity());
            servicios ??= NuevoAmbito();
            var userManager = servicios.GetRequiredService<UserManager<IdentityUser>>();
            var usuario = await userManager.FindByNameAsync(nombreUsuario)
                ?? throw new InvalidOperationException("No existe el usuario de prueba " + nombreUsuario);
            var fabrica = servicios.GetRequiredService<IUserClaimsPrincipalFactory<IdentityUser>>();
            return await fabrica.CreateAsync(usuario);
        }

        // Controlador listo para llamar a sus acciones, con el usuario y la sesión indicados
        public async Task<T> ControladorAsync<T>(string? nombreUsuario, SesionMemoria? sesion = null) where T : Controller
        {
            var servicios = NuevoAmbito();
            var http = new DefaultHttpContext { RequestServices = servicios };
            http.User = await PrincipalAsync(nombreUsuario, servicios);
            http.Session = sesion ?? new SesionMemoria();

            var controlador = ActivatorUtilities.CreateInstance<T>(servicios);
            controlador.ControllerContext = new ControllerContext(new ActionContext(http, new RouteData(), new ControllerActionDescriptor()));
            controlador.TempData = new TempDataDictionary(http, new TempDataVacio());
            return controlador;
        }

        // Página de Identity (Register, Login) lista para llamar a OnPostAsync
        public async Task<T> PaginaAsync<T>(string? nombreUsuario) where T : PageModel
        {
            var servicios = NuevoAmbito();
            var http = new DefaultHttpContext { RequestServices = servicios };
            http.User = await PrincipalAsync(nombreUsuario, servicios);
            http.Request.Scheme = "https";
            http.Request.Host = new HostString("localhost");

            // SignInManager escribe la cookie de sesión sobre este HttpContext
            servicios.GetRequiredService<SignInManager<IdentityUser>>().Context = http;

            var accion = new ActionContext(http, new RouteData(), new Microsoft.AspNetCore.Mvc.RazorPages.CompiledPageActionDescriptor());
            var pagina = ActivatorUtilities.CreateInstance<T>(servicios);
            pagina.PageContext = new PageContext(accion);
            pagina.Url = new UrlFalso(accion);
            pagina.TempData = new TempDataDictionary(http, new TempDataVacio());
            return pagina;
        }
    }

    // Solo Identity (CP-001 a CP-004, PU-07): no necesita MongoDB
    public class EntornoIdentity : EntornoBase
    {
        public override async Task InitializeAsync()
        {
            Servicios = ServiciosPrueba.Crear(null);
            await PrepararIdentityAsync();
        }
    }

    // Identity en memoria + MongoDB real en una base temporal con la misma estructura que la del proyecto
    public class EntornoMongo : EntornoBase
    {
        public static string Conexion => Environment.GetEnvironmentVariable("AEROLINEA_PRUEBAS_MONGO") ?? "mongodb://localhost:27017";
        public static string BaseOrigen => Environment.GetEnvironmentVariable("AEROLINEA_PRUEBAS_BD_ORIGEN") ?? "AerolineaVIP_MongoBD";

        private MongoClient _cliente = null!;
        public string NombreBase { get; } = "AerolineaVIP_Pruebas_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        public IMongoDatabase BaseDatos { get; private set; } = null!;
        public AerolineaMongoContext Contexto => Servicios.GetRequiredService<AerolineaMongoContext>();
        public DatosPrueba Datos { get; private set; } = null!;

        public override async Task InitializeAsync()
        {
            ServiciosPrueba.RegistrarConvencionMongo();
            _cliente = new MongoClient(Conexion);
            BaseDatos = _cliente.GetDatabase(NombreBase);
            await CopiarEstructuraAsync(_cliente.GetDatabase(BaseOrigen), BaseDatos);

            Servicios = ServiciosPrueba.Crear(BaseDatos);
            await PrepararIdentityAsync();

            Datos = new DatosPrueba(Contexto);
            await Datos.CargarInicialesAsync();
        }

        public override async Task DisposeAsync()
        {
            await base.DisposeAsync();
            if (_cliente != null) await _cliente.DropDatabaseAsync(NombreBase);
        }

        // Solo LEE la base del proyecto: copia a la base temporal las colecciones con su $jsonSchema,
        // sus índices y los catálogos. La base del proyecto no se modifica.
        private static async Task CopiarEstructuraAsync(IMongoDatabase origen, IMongoDatabase destino)
        {
            List<BsonDocument> colecciones = await (await origen.ListCollectionsAsync()).ToListAsync();
            if (!colecciones.Any(c => c["name"].AsString == "catalogos"))
                throw new InvalidOperationException("No se encontró la base " + BaseOrigen + ". Ejecute primero los scripts de la carpeta database.");

            foreach (BsonDocument info in colecciones)
            {
                string nombre = info["name"].AsString;
                if (info.GetValue("type", "collection").AsString != "collection" || nombre.StartsWith("system.")) continue;

                BsonDocument opciones = info.GetValue("options", new BsonDocument()).AsBsonDocument;
                var crear = new BsonDocument("create", nombre);
                foreach (string campo in new[] { "validator", "validationLevel", "validationAction" })
                {
                    if (opciones.Contains(campo)) crear[campo] = opciones[campo];
                }
                await destino.RunCommandAsync<BsonDocument>(crear);

                List<BsonDocument> indices = await (await origen.GetCollection<BsonDocument>(nombre).Indexes.ListAsync()).ToListAsync();
                var lista = new BsonArray();
                foreach (BsonDocument indice in indices.Where(i => i["name"].AsString != "_id_"))
                {
                    var nuevo = new BsonDocument { { "key", indice["key"] }, { "name", indice["name"] } };
                    if (indice.Contains("unique")) nuevo["unique"] = indice["unique"];
                    lista.Add(nuevo);
                }
                if (lista.Count > 0)
                    await destino.RunCommandAsync<BsonDocument>(new BsonDocument { { "createIndexes", nombre }, { "indexes", lista } });
            }

            // Catálogos (estados, métodos de pago, marcas de tarjeta) y datos del emisor
            foreach (string nombre in new[] { "catalogos", "datosEmisor" })
            {
                List<BsonDocument> documentos = await origen.GetCollection<BsonDocument>(nombre).Find(new BsonDocument()).ToListAsync();
                if (documentos.Count > 0) await destino.GetCollection<BsonDocument>(nombre).InsertManyAsync(documentos);
            }
        }
    }

    [CollectionDefinition("Identity")]
    public class ColeccionIdentity : ICollectionFixture<EntornoIdentity> { }

    // Las pruebas con base de datos se ejecutan una tras otra sobre la misma base temporal
    [CollectionDefinition("Mongo")]
    public class ColeccionMongo : ICollectionFixture<EntornoMongo> { }
}
