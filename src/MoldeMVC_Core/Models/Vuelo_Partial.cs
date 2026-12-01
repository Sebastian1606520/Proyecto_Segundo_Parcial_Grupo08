using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson.Serialization.Attributes;
using System.ComponentModel.DataAnnotations;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(VueloMetadata))]
    public partial class Vuelo
    {
        public const int CapacidadMaximaVIP = 7;
        public const int TiempoMinimoEnTierra = 45;

        public string CodigoVuelo => "VIP" + IdSql.ToString("D5");

        public string DiaTexto => Frecuencia.Dias[(int)FechaOperacion.DayOfWeek == 0 ? 7 : (int)FechaOperacion.DayOfWeek];
        public string ClaseEstado => Estado == "CONFIRMADO" ? "ev-confirmado"
            : (Estado == "CANCELADO" ? "ev-cancelado"
            : (Estado == "COMPLETADO" ? "ev-completado" : "ev-programado"));
        public string TextoEstado => Estado == "CONFIRMADO" ? "Confirmado"
            : (Estado == "CANCELADO" ? "Cancelado"
            : (Estado == "COMPLETADO" ? "Completado" : "Programado"));
        public string CodigoOrigen => Ruta.Origen.CodigoIATA;
        public string CodigoDestino => Ruta.Destino.CodigoIATA;
        public string CiudadOrigen => Ruta.Origen.Localidad;
        public string CiudadDestino => Ruta.Destino.Localidad;

        public TimeSpan HoraSalida => TimeSpan.Parse(Frecuencia.HoraSalida);
        public TimeSpan HoraLlegada => TimeSpan.Parse(Frecuencia.HoraLlegada);
        public DateTime Salida => FechaOperacion.Date.Add(HoraSalida);
        public DateTime Llegada => FechaOperacion.Date.Add(HoraLlegada);

        public int Capacidad => Aeronave?.CapacidadAsientos ?? CapacidadMaximaVIP;

        [BsonIgnore]
        public List<Asignacion> Ocupaciones { get; set; } = new();

        [BsonIgnore]
        public List<Asiento> AsientosCabina { get; set; } = new();

        public int AsientosOcupados => Ocupaciones.Count;
        public int AsientosReservados => Ocupaciones.Count(o => o.Estado == "PENDIENTE");
        public int AsientosConfirmados => Ocupaciones.Count(o => o.Estado == "CONFIRMADA");
        public int AsientosDisponibles => Math.Max(0, Capacidad - AsientosOcupados);

        public bool YaPartio => Salida <= DateTime.Now;
        public bool PermiteVentaPorHorario => (Salida - DateTime.Now).TotalMinutes >= 60;

        public bool EsVendible(int pasajerosSolicitados = 1)
        {
            return !YaPartio
                && PermiteVentaPorHorario
                && Estado != "CANCELADO"
                && Estado != "COMPLETADO"
                && Aeronave != null
                && AsientosDisponibles >= pasajerosSolicitados;
        }

        public string Jornada => HoraSalida.Hours < 12 ? "manana" : HoraSalida.Hours < 18 ? "tarde" : "noche";

        public string DescripcionJornada => HoraSalida.Hours < 12 ? "Vuelo de mañana"
            : HoraSalida.Hours < 18 ? "Vuelo de tarde" : "Vuelo nocturno";

        public string EstadoAsiento(int numeroAsiento)
        {
            var ocupacion = Ocupaciones.FirstOrDefault(o => o.NumeroAsiento == numeroAsiento);
            if (ocupacion == null) return "disponible";
            return ocupacion.Estado == "CONFIRMADA" ? "ocupado" : "reservado";
        }

        public static List<Vuelo>? TramosDelItinerario(Vuelo vuelo, List<Vuelo> vuelosDelDia)
        {
            if (vuelo.Frecuencia.DiaSemana != 7) return new List<Vuelo> { vuelo };

            bool esIda = vuelo.CodigoOrigen == "UIO" || vuelo.CodigoDestino == "GPS";
            string origen = esIda ? "UIO" : "GPS";
            string destino = esIda ? "GPS" : "UIO";

            var tramo1 = vuelosDelDia.FirstOrDefault(v => v.CodigoOrigen == origen && v.CodigoDestino == "GYE");
            var tramo2 = vuelosDelDia.FirstOrDefault(v => v.CodigoOrigen == "GYE" && v.CodigoDestino == destino);
            return tramo1 != null && tramo2 != null ? new List<Vuelo> { tramo1, tramo2 } : null;
        }

        public void CargarCabina(Aeronave? aeronave)
        {
            AsientosCabina = aeronave == null ? new List<Asiento>() : aeronave.Asientos.OrderBy(a => a.NumeroAsiento).ToList();
            foreach (var asiento in AsientosCabina)
            {
                asiento.Estado = EstadoAsiento(asiento.NumeroAsiento);
            }
        }

        public static AeronaveVuelo EmbeberAeronave(Aeronave aeronave)
        {
            return new AeronaveVuelo
            {
                AeronaveId = aeronave.Id!,
                Matricula = aeronave.Matricula,
                Modelo = aeronave.Modelo.Nombre,
                Fabricante = aeronave.Modelo.Fabricante,
                CapacidadAsientos = aeronave.Modelo.CapacidadAsientos
            };
        }

        public static List<string[]> BuscarConflictos(List<Vuelo> vuelos)
        {
            List<string[]> resultado = new List<string[]>();
            var porAeronave = vuelos.Where(v => v.Aeronave != null && v.Estado != "CANCELADO").GroupBy(v => v.Aeronave!.Matricula);

            foreach (var grupo in porAeronave)
            {
                List<Vuelo> lista = grupo.OrderBy(v => v.Salida).ToList();
                for (int i = 1; i < lista.Count; i++)
                {
                    Vuelo anterior = lista[i - 1];
                    Vuelo actual = lista[i];

                    if (anterior.FechaOperacion == actual.FechaOperacion)
                    {
                        double minutos = (actual.Salida - anterior.Llegada).TotalMinutes;
                        if (minutos < TiempoMinimoEnTierra)
                        {
                            resultado.Add(new[] { "CONFLICTO", "La aeronave " + grupo.Key + " tiene " + anterior.CodigoVuelo + " y " + actual.CodigoVuelo
                                + " el " + actual.FechaOperacion.ToString("dd/MM/yyyy") + " con solo " + minutos + " min en tierra (mínimo " + TiempoMinimoEnTierra + ")." });
                        }
                        if (anterior.CodigoDestino != actual.CodigoOrigen)
                        {
                            resultado.Add(new[] { "CONFLICTO", "La aeronave " + grupo.Key + " termina " + anterior.CodigoVuelo + " en " + anterior.CodigoDestino
                                + " pero " + actual.CodigoVuelo + " sale de " + actual.CodigoOrigen + " el mismo día." });
                        }
                    }
                    else if (anterior.CodigoDestino != actual.CodigoOrigen)
                    {
                        resultado.Add(new[] { "ADVERTENCIA", "La aeronave " + grupo.Key + " pernocta en " + anterior.CodigoDestino + " tras " + anterior.CodigoVuelo
                            + " (" + anterior.FechaOperacion.ToString("dd/MM") + ") y su siguiente vuelo " + actual.CodigoVuelo + " sale de " + actual.CodigoOrigen
                            + " (" + actual.FechaOperacion.ToString("dd/MM") + "). Requiere traslado sin pasajeros." });
                    }
                }
            }
            return resultado;
        }
    }

    public class VueloMetadata
    {
        [Display(Name = "Fecha de operación")]
        [Required(ErrorMessage = "La fecha de operación es obligatoria.")]
        [DataType(DataType.Date)]
        public DateTime FechaOperacion { get; set; }

        [Display(Name = "Estado del vuelo")]
        [Required(ErrorMessage = "Seleccione el estado.")]
        public string Estado { get; set; } = null!;
    }
}