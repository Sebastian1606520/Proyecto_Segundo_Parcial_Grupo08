using MongoDB.Driver;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Data
{
    public class AerolineaMongoContext
    {
        public IMongoCollection<Catalogo> Catalogos { get; }
        public IMongoCollection<Aeropuerto> Aeropuertos { get; }
        public IMongoCollection<Ruta> Rutas { get; }
        public IMongoCollection<Aeronave> Aeronaves { get; }
        public IMongoCollection<Vuelo> Vuelos { get; }
        public IMongoCollection<Pasajero> Pasajeros { get; }
        public IMongoCollection<Itinerario> Itinerarios { get; }
        public IMongoCollection<Reserva> Reservas { get; }
        public IMongoCollection<Asignacion> Asignaciones { get; }
        public IMongoCollection<Compra> Compras { get; }
        public IMongoCollection<DatosEmisor> DatosEmisor { get; }

        public AerolineaMongoContext(IMongoDatabase database)
        {
            Catalogos = database.GetCollection<Catalogo>("catalogos");
            Aeropuertos = database.GetCollection<Aeropuerto>("aeropuertos");
            Rutas = database.GetCollection<Ruta>("rutas");
            Aeronaves = database.GetCollection<Aeronave>("aeronaves");
            Vuelos = database.GetCollection<Vuelo>("vuelos");
            Pasajeros = database.GetCollection<Pasajero>("pasajeros");
            Itinerarios = database.GetCollection<Itinerario>("itinerarios");
            Reservas = database.GetCollection<Reserva>("reservas");
            Asignaciones = database.GetCollection<Asignacion>("asignaciones");
            Compras = database.GetCollection<Compra>("compras");
            DatosEmisor = database.GetCollection<DatosEmisor>("datosEmisor");
        }

        // Mensaje para el usuario cuando MongoDB rechaza una escritura (como en el CRUD de clase)
        public static string MensajeMongo(MongoWriteException ex)
        {
            if (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
                return "MongoDB rechazó el registro: ya existe un documento con la misma clave única.";
            if (ex.WriteError?.Code == 121)
                return "MongoDB rechazó el registro: el documento no cumple el esquema de validación ($jsonSchema).";
            return "Error al guardar en MongoDB: " + ex.Message;
        }

        // idSql es obligatorio y único en el $jsonSchema: el siguiente es el máximo + 1.
        // Ejemplo: await _context.SiguienteIdAsync(_context.Vuelos, v => v.IdSql)
        public async Task<int> SiguienteIdAsync<T>(IMongoCollection<T> coleccion, Func<T, int> idSql)
        {
            var todos = await coleccion.Find(_ => true).ToListAsync();
            return todos.Count == 0 ? 1 : todos.Max(idSql) + 1;
        }

        // Lo mismo para los pagos y comprobantes, que van dentro de cada compra
        public async Task<int> SiguienteIdPagoAsync()
        {
            var compras = await Compras.Find(_ => true).ToListAsync();
            var pagos = compras.SelectMany(c => c.Pagos).ToList();
            return pagos.Count == 0 ? 1 : pagos.Max(p => p.IdSql) + 1;
        }

        public async Task<int> SiguienteIdComprobanteAsync()
        {
            var compras = await Compras.Find(_ => true).ToListAsync();
            var comprobantes = compras.SelectMany(c => c.Comprobantes).ToList();
            return comprobantes.Count == 0 ? 1 : comprobantes.Max(c => c.IdSql) + 1;
        }

        // Y para el check-in, que va dentro de cada asignación
        public async Task<int> SiguienteIdCheckInAsync()
        {
            var conCheckIn = await Asignaciones.Find(a => a.CheckIn != null).ToListAsync();
            return conCheckIn.Count == 0 ? 1 : conCheckIn.Max(a => a.CheckIn!.IdSql) + 1;
        }

        // DP-07: una reserva pendiente vencida pasa a EXPIRADA y sus asientos quedan libres
        public async Task LiberarVencidasAsync()
        {
            var reservasVencidas = await Reservas
                .Find(r => r.Estado == "PENDIENTE" && r.FechaExpiracion != null && r.FechaExpiracion < DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Utc))
                .ToListAsync();
            var vencidas = reservasVencidas.Select(r => r.Id).ToList();
            if (vencidas.Count == 0) return;

            await Reservas.UpdateManyAsync(r => vencidas.Contains(r.Id),
                Builders<Reserva>.Update.Set(r => r.Estado, "EXPIRADA"));
            await Asignaciones.UpdateManyAsync(a => vencidas.Contains(a.ReservaId) && a.Estado == "PENDIENTE",
                Builders<Asignacion>.Update.Set(a => a.Estado, "LIBERADA"));
        }

        // Carga en cada vuelo los asientos que ocupan inventario (PENDIENTE = morado, CONFIRMADA = rojo)
        public async Task CargarOcupacionesAsync(IEnumerable<Vuelo> vuelos)
        {
            await LiberarVencidasAsync();

            var catalogoEstados = await Catalogos
                .Find(c => c.Tipo == "EstadoAsignacion" && c.OcupaInventario == true)
                .ToListAsync();
            var estados = catalogoEstados.Select(c => c.Codigo).ToList();
            var lista = vuelos.ToList();
            var ids = lista.Select(v => v.Id).ToList();

            var ocupados = await Asignaciones
                .Find(a => ids.Contains(a.VueloId) && estados.Contains(a.Estado))
                .ToListAsync();

            foreach (var vuelo in lista)
            {
                vuelo.Ocupaciones = ocupados.Where(o => o.VueloId == vuelo.Id).ToList();
            }
        }

        // Carga en cada reserva sus asignaciones, sus vuelos (en orden de salida) y su última compra
        public async Task CargarDetalleAsync(IEnumerable<Reserva> reservas)
        {
            var lista = reservas.ToList();
            var ids = lista.Select(r => r.Id).ToList();

            var asignaciones = await Asignaciones.Find(a => ids.Contains(a.ReservaId)).ToListAsync();
            var vueloIds = asignaciones.Select(a => a.VueloId).Distinct().ToList();
            var vuelos = await Vuelos.Find(v => vueloIds.Contains(v.Id)).ToListAsync();
            var compras = await Compras.Find(c => ids.Contains(c.ReservaId)).ToListAsync();

            foreach (var r in lista)
            {
                r.Asignaciones = asignaciones.Where(a => a.ReservaId == r.Id).ToList();
                var propios = r.Asignaciones.Select(a => a.VueloId).ToHashSet();
                r.Tramos = vuelos.Where(v => propios.Contains(v.Id!)).OrderBy(v => v.Salida).ToList();
                r.Compra = compras.Where(c => c.ReservaId == r.Id).OrderByDescending(c => c.FechaCompra).FirstOrDefault();
            }
        }

        public async Task<List<Catalogo>> CatalogoAsync(string tipo)
        {
            return await Catalogos.Find(c => c.Tipo == tipo).SortBy(c => c.Codigo).ToListAsync();
        }

        // Cambia la aeronave o el estado de un vuelo (pantalla 18 y CRUD). Devuelve null si se guardó, o el error.
        public async Task<string?> ActualizarVueloAsync(string id, string? aeronaveId, string? estado)
        {
            Vuelo? vuelo = await Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
            if (vuelo == null) return "El vuelo no existe.";

            if (vuelo.Estado == "COMPLETADO")
                return "El vuelo " + vuelo.CodigoVuelo + " está completado y no puede modificarse.";

            List<Catalogo> estados = await CatalogoAsync("EstadoVuelo");
            if (string.IsNullOrEmpty(estado) || !estados.Any(e => e.Codigo == estado))
                return "Seleccione un estado válido.";

            bool cambiaAeronave = vuelo.Aeronave?.AeronaveId != aeronaveId;
            if (cambiaAeronave && vuelo.Estado == "CANCELADO")
                return "El vuelo " + vuelo.CodigoVuelo + " está cancelado y no admite cambios de aeronave.";

            await CargarOcupacionesAsync(new List<Vuelo> { vuelo });
            if (string.IsNullOrEmpty(aeronaveId) && vuelo.AsientosOcupados > 0)
                return "El vuelo " + vuelo.CodigoVuelo + " tiene " + vuelo.AsientosOcupados + " asientos vigentes; no puede quedar sin aeronave.";

            AeronaveVuelo? nueva = vuelo.Aeronave;
            if (cambiaAeronave)
            {
                nueva = null;
                if (!string.IsNullOrEmpty(aeronaveId))
                {
                    Aeronave? aeronave = await Aeronaves.Find(a => a.Id == aeronaveId).FirstOrDefaultAsync();
                    if (aeronave == null || aeronave.Estado != "DISPONIBLE")
                        return "La aeronave seleccionada no está disponible para nuevas asignaciones.";

                    if (estado != "CANCELADO")
                    {
                        string? conflicto = await ValidarAsignacionAsync(vuelo, aeronave);
                        if (conflicto != null) return conflicto;
                    }
                    nueva = Vuelo.EmbeberAeronave(aeronave);
                }
            }

            await Vuelos.UpdateOneAsync(v => v.Id == id, Builders<Vuelo>.Update
                .Set(v => v.Aeronave, nueva)
                .Set(v => v.Estado, estado));
            return null;
        }

        // Tiempo mínimo en tierra y continuidad de aeropuerto con los vuelos del mismo día de esa aeronave
        public async Task<string?> ValidarAsignacionAsync(Vuelo vuelo, Aeronave aeronave)
        {
            List<Vuelo> mismoDia = await Vuelos
                .Find(v => v.Aeronave != null && v.Aeronave.AeronaveId == aeronave.Id && v.FechaOperacion == vuelo.FechaOperacion
                        && v.Id != vuelo.Id && v.Estado != "CANCELADO")
                .ToListAsync();

            Vuelo? anterior = mismoDia.Where(v => v.Salida < vuelo.Salida).OrderByDescending(v => v.Salida).FirstOrDefault();
            Vuelo? siguiente = mismoDia.Where(v => v.Salida > vuelo.Salida).OrderBy(v => v.Salida).FirstOrDefault();

            if (anterior != null && ((vuelo.Salida - anterior.Llegada).TotalMinutes < Vuelo.TiempoMinimoEnTierra || anterior.CodigoDestino != vuelo.CodigoOrigen))
                return MensajeConflicto(aeronave, anterior);

            if (siguiente != null && ((siguiente.Salida - vuelo.Llegada).TotalMinutes < Vuelo.TiempoMinimoEnTierra || vuelo.CodigoDestino != siguiente.CodigoOrigen))
                return MensajeConflicto(aeronave, siguiente);

            return null;
        }

        private static string MensajeConflicto(Aeronave aeronave, Vuelo otro)
        {
            return "Conflicto operativo: la aeronave " + aeronave.Matricula + " ya tiene el vuelo " + otro.CodigoVuelo
                + " (" + otro.HoraSalida.ToString(@"hh\:mm") + "–" + otro.HoraLlegada.ToString(@"hh\:mm")
                + ") y no cumple el tiempo en tierra o la continuidad de aeropuerto. No se guardó la asignación.";
        }
    }
}
