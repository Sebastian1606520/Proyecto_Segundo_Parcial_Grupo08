namespace MoldeMVC_Core.Models.Utilitario
{
    // Módulos CRUD cuyos permisos el Superusuario activa por rol
    public static class ModulosSistema
    {
        public const string Aeropuertos = "Aeropuertos";
        public const string Rutas = "Rutas";
        public const string Aeronaves = "Aeronaves";
        public const string Vuelos = "Vuelos";
        public const string Itinerarios = "Itinerarios";
        public const string Pasajeros = "Pasajeros";
        public const string Reservas = "Reservas";
        public const string Asignaciones = "Asignaciones";
        public const string Compras = "Compras";
        public const string Catalogos = "Catalogos";
        public const string Emisor = "Emisor";

        public static readonly string[] Todos = { Aeropuertos, Rutas, Aeronaves, Vuelos, Itinerarios, Pasajeros,
                                                  Reservas, Asignaciones, Compras, Catalogos, Emisor };

        // Mantenimientos del menú y del dashboard: { controlador, módulo, título }
        public static readonly string[][] Mantenimientos =
        {
            new[] { "Aeropuerto", Aeropuertos, "Aeropuertos" },
            new[] { "Ruta", Rutas, "Rutas y frecuencias" },
            new[] { "Aeronave", Aeronaves, "Aeronaves" },
            new[] { "Vuelo", Vuelos, "Vuelos" },
            new[] { "Itinerario", Itinerarios, "Itinerarios y tramos" }
        };
    }

    // Acciones del CRUD que se guardan como claims del rol (AspNetRoleClaims)
    public static class AccionesPermiso
    {
        public const string TipoClaim = "Permiso";

        public const string Crear = "Crear";
        public const string Ver = "Ver";
        public const string Actualizar = "Actualizar";
        public const string Eliminar = "Eliminar";

        public static readonly string[] Todas = { Crear, Ver, Actualizar, Eliminar };

        // Valor del claim, por ejemplo "Vuelos.Crear"
        public static string Valor(string modulo, string accion) => modulo + "." + accion;
    }
}
