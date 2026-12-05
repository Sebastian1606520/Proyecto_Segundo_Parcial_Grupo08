using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Utilitario.Calculos;

namespace MoldeMVC_Core.Pruebas.Infraestructura
{
    // Datos de prueba propuestos en el enunciado (13.7.1):
    // AV-01, AV-02 y AV-03 (Embraer Phenom 300E, 7 asientos), ruta Guayaquil martes/jueves/sábado,
    // ruta Manta lunes/miércoles/viernes, ruta Galápagos con cuatro tramos dominicales y pasajeros ficticios.
    public class DatosPrueba
    {
        // Frecuencias (mismos idSql y horarios que database/02_Datos_AerolineaVIP_Mongo.js)
        public const int UioGyeMartes0900 = 1, UioGyeMartes1900 = 3, GyeUioMartes1400 = 2;
        public const int UioGyeJueves0900 = 4, UioGyeJueves1900 = 6, UioGyeSabado0900 = 7, GyeUioSabado1400 = 8;
        public const int UioMecLunes0900 = 10, UioMecLunes1900 = 12, MecUioLunes1400 = 11;
        public const int UioMecMiercoles0900 = 13, UioMecViernes0900 = 16, MecUioViernes1400 = 17;
        public const int UioGyeDomingo0900 = 19, GyeGpsDomingo1100 = 20, GpsGyeDomingo1500 = 21, GyeUioDomingo1800 = 22;

        private static int _semana = 1;
        private static int _cedula = 0;
        private readonly AerolineaMongoContext _c;

        public Dictionary<string, Aeropuerto> Aeropuertos { get; } = new();
        public Dictionary<string, Aeronave> Aeronaves { get; } = new();
        public List<Ruta> Rutas { get; } = new();

        public DatosPrueba(AerolineaMongoContext contexto) { _c = contexto; }

        public async Task CargarInicialesAsync()
        {
            var aeropuertos = new[]
            {
                new Aeropuerto { IdSql = 1, CodigoIATA = "UIO", Nombre = "Aeropuerto Internacional Mariscal Sucre", Localidad = "Quito" },
                new Aeropuerto { IdSql = 2, CodigoIATA = "GYE", Nombre = "Aeropuerto Internacional José Joaquín de Olmedo", Localidad = "Guayaquil" },
                new Aeropuerto { IdSql = 3, CodigoIATA = "MEC", Nombre = "Aeropuerto Internacional Eloy Alfaro", Localidad = "Manta" },
                new Aeropuerto { IdSql = 4, CodigoIATA = "GPS", Nombre = "Aeropuerto Ecológico Seymour", Localidad = "Galápagos" }
            };
            foreach (var a in aeropuertos)
            {
                await _c.Aeropuertos.InsertOneAsync(a);
                Aeropuertos[a.CodigoIATA] = a;
            }

            for (int i = 1; i <= 3; i++)
            {
                var aeronave = new Aeronave
                {
                    IdSql = i,
                    Matricula = "AV-0" + i,
                    Estado = "DISPONIBLE",
                    Modelo = new ModeloAeronave { IdSql = 1, Fabricante = "Embraer", Nombre = "Phenom 300E", CapacidadAsientos = 7 },
                    Asientos = Aeronave.AsientosEstandar()
                };
                await _c.Aeronaves.InsertOneAsync(aeronave);
                Aeronaves[aeronave.Matricula] = aeronave;
            }

            await RutaAsync(1, "UIO", "GYE", (1, 2, "09:00:00", "10:00:00"), (3, 2, "19:00:00", "20:00:00"), (4, 4, "09:00:00", "10:00:00"),
                (6, 4, "19:00:00", "20:00:00"), (7, 6, "09:00:00", "10:00:00"), (9, 6, "19:00:00", "20:00:00"), (19, 7, "09:00:00", "10:00:00"));
            await RutaAsync(2, "GYE", "UIO", (2, 2, "14:00:00", "15:00:00"), (5, 4, "14:00:00", "15:00:00"), (8, 6, "14:00:00", "15:00:00"),
                (22, 7, "18:00:00", "19:00:00"));
            await RutaAsync(3, "UIO", "MEC", (10, 1, "09:00:00", "10:00:00"), (12, 1, "19:00:00", "20:00:00"), (13, 3, "09:00:00", "10:00:00"),
                (15, 3, "19:00:00", "20:00:00"), (16, 5, "09:00:00", "10:00:00"), (18, 5, "19:00:00", "20:00:00"));
            await RutaAsync(4, "MEC", "UIO", (11, 1, "14:00:00", "15:00:00"), (14, 3, "14:00:00", "15:00:00"), (17, 5, "14:00:00", "15:00:00"));
            await RutaAsync(5, "GYE", "GPS", (20, 7, "11:00:00", "13:00:00"));
            await RutaAsync(6, "GPS", "GYE", (21, 7, "15:00:00", "17:00:00"));
        }

        private async Task RutaAsync(int idSql, string origen, string destino, params (int id, int dia, string sale, string llega)[] frecuencias)
        {
            var ruta = new Ruta
            {
                IdSql = idSql,
                Origen = Resumen(origen),
                Destino = Resumen(destino),
                TarifaReferencial = 450m,
                Activa = true,
                Frecuencias = frecuencias.Select(f => new Frecuencia { IdSql = f.id, DiaSemana = f.dia, HoraSalida = f.sale, HoraLlegada = f.llega, Activa = true }).ToList()
            };
            await _c.Rutas.InsertOneAsync(ruta);
            Rutas.Add(ruta);
        }

        public AeropuertoResumen Resumen(string iata)
        {
            var a = Aeropuertos[iata];
            return new AeropuertoResumen { AeropuertoId = a.Id!, CodigoIATA = a.CodigoIATA, Nombre = a.Nombre, Localidad = a.Localidad };
        }

        public Ruta RutaDe(string origen, string destino) =>
            Rutas.First(r => r.Origen.CodigoIATA == origen && r.Destino.CodigoIATA == destino);

        // Una fecha futura con ese día de la semana; cada llamada usa una semana distinta para que las pruebas no se crucen
        public static DateTime FechaLibre(DayOfWeek dia)
        {
            int semana = Interlocked.Increment(ref _semana);
            DateTime fecha = DateTime.Today.AddDays(7 * semana);
            while (fecha.DayOfWeek != dia) fecha = fecha.AddDays(1);
            return fecha;
        }

        // Cédula ecuatoriana válida (módulo 10) y distinta en cada llamada: pasajeros ficticios
        public static string NuevaCedula()
        {
            string baseCedula = "170" + Interlocked.Increment(ref _cedula).ToString("D6");
            int[] coeficientes = { 2, 1, 2, 1, 2, 1, 2, 1, 2 };
            int suma = 0;
            for (int i = 0; i < 9; i++)
            {
                int producto = (baseCedula[i] - '0') * coeficientes[i];
                suma += producto >= 10 ? producto - 9 : producto;
            }
            int verificador = suma % 10 == 0 ? 0 : 10 - suma % 10;
            return baseCedula + verificador;
        }

        // Pasajero tal como llega del formulario de la pantalla 9 (todavía sin guardar)
        public static Pasajero PasajeroFormulario(string nombres, string apellidos, string? cedula = null)
        {
            return new Pasajero
            {
                TipoDocumento = new TipoDocumento { Codigo = "CEDULA", Descripcion = "Cédula de identidad" },
                NumeroDocumento = cedula ?? NuevaCedula(),
                Nombres = nombres,
                Apellidos = apellidos,
                Correo = "pasajero.ficticio@pruebas.ec"
            };
        }

        public async Task<Pasajero> CrearPasajeroAsync(string nombres, string apellidos)
        {
            Pasajero p = PasajeroFormulario(nombres, apellidos);
            p.IdSql = await _c.SiguienteIdAsync(_c.Pasajeros, x => x.IdSql);
            p.FechaRegistro = Fechas.Ahora;
            await _c.Pasajeros.InsertOneAsync(p);
            return p;
        }

        // Vuelo de una frecuencia programada en la fecha indicada
        public async Task<Vuelo> CrearVueloAsync(int frecuenciaIdSql, DateTime fecha, string? matricula = "AV-01", string estado = "PROGRAMADO")
        {
            Ruta ruta = Rutas.First(r => r.Frecuencias.Any(f => f.IdSql == frecuenciaIdSql));
            Frecuencia frecuencia = ruta.Frecuencias.First(f => f.IdSql == frecuenciaIdSql);
            return await InsertarVueloAsync(ruta, frecuencia, fecha, matricula, estado);
        }

        // Vuelo con un horario puntual (por ejemplo, mañana a las 23:00 para abrir la ventana de check-in)
        public async Task<Vuelo> CrearVueloEnHorarioAsync(string origen, string destino, DateTime fecha, string salida, string llegada,
                                                          string? matricula = "AV-02", string estado = "PROGRAMADO")
        {
            Ruta ruta = RutaDe(origen, destino);
            int dia = fecha.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)fecha.DayOfWeek;
            var frecuencia = new Frecuencia { IdSql = 900 + dia, DiaSemana = dia, HoraSalida = salida, HoraLlegada = llegada, Activa = true };
            return await InsertarVueloAsync(ruta, frecuencia, fecha, matricula, estado);
        }

        private async Task<Vuelo> InsertarVueloAsync(Ruta ruta, Frecuencia frecuencia, DateTime fecha, string? matricula, string estado)
        {
            var vuelo = new Vuelo
            {
                IdSql = await _c.SiguienteIdAsync(_c.Vuelos, x => x.IdSql),
                FechaOperacion = Fechas.ParaMongo(fecha.Date),
                Estado = estado,
                Ruta = new RutaVuelo { RutaId = ruta.Id!, TarifaReferencial = ruta.TarifaReferencial, Origen = ruta.Origen, Destino = ruta.Destino },
                Frecuencia = frecuencia,
                Aeronave = matricula == null ? null : Vuelo.EmbeberAeronave(Aeronaves[matricula])
            };
            await _c.Vuelos.InsertOneAsync(vuelo);
            return vuelo;
        }

        // Precondición de varios casos: una reserva ya registrada con sus asientos (un pasajero por asiento)
        public async Task<Reserva> CrearReservaAsync(string usuarioId, Vuelo vuelo, IEnumerable<int> asientos, string estado = "PENDIENTE")
        {
            var reserva = new Reserva
            {
                IdSql = await _c.SiguienteIdAsync(_c.Reservas, x => x.IdSql),
                UsuarioId = usuarioId,
                FechaCreacion = Fechas.Ahora,
                FechaExpiracion = estado == "PENDIENTE" ? Fechas.ParaMongo(DateTime.Now.AddMinutes(Reserva.RetencionReservaMin)) : null,
                Estado = estado
            };
            reserva.CodigoReserva = "RV" + reserva.IdSql.ToString("D8");
            await _c.Reservas.InsertOneAsync(reserva);

            int n = 0;
            foreach (int asiento in asientos)
            {
                Pasajero p = await CrearPasajeroAsync("Pasajero", "Ficticio " + (char)('A' + n++));
                await _c.Asignaciones.InsertOneAsync(new Asignacion
                {
                    IdSql = await _c.SiguienteIdAsync(_c.Asignaciones, x => x.IdSql),
                    ReservaId = reserva.Id!,
                    PasajeroId = p.Id!,
                    VueloId = vuelo.Id!,
                    NumeroAsiento = asiento,
                    ImporteTramo = vuelo.Ruta.TarifaReferencial,
                    Estado = estado == "CONFIRMADA" ? "CONFIRMADA" : "PENDIENTE",
                    FechaAsignacion = Fechas.Ahora
                });
            }
            return reserva;
        }

        public async Task<List<Asignacion>> AsignacionesDeAsync(string reservaId) =>
            await _c.Asignaciones.Find(a => a.ReservaId == reservaId).ToListAsync();

        public async Task<Pasajero> PasajeroDeAsync(string pasajeroId) =>
            await _c.Pasajeros.Find(p => p.Id == pasajeroId).FirstOrDefaultAsync();

        public async Task<Reserva> ReservaAsync(string reservaId) =>
            await _c.Reservas.Find(r => r.Id == reservaId).FirstOrDefaultAsync();

        public async Task<List<Compra>> ComprasDeAsync(string reservaId) =>
            await _c.Compras.Find(c => c.ReservaId == reservaId).ToListAsync();

        // Asignaciones que ocupan el asiento (PENDIENTE = reservado, CONFIRMADA = ocupado)
        public async Task<List<Asignacion>> OcupantesAsync(string vueloId, int asiento) =>
            await _c.Asignaciones.Find(a => a.VueloId == vueloId && a.NumeroAsiento == asiento
                                         && (a.Estado == "PENDIENTE" || a.Estado == "CONFIRMADA")).ToListAsync();
    }
}
