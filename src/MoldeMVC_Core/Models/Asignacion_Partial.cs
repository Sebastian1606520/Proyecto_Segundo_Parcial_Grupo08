using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    public partial class Asignacion
    {
        public const int AperturaCheckInHoras = 48;

        // Vuelo (tramo) de la asignación, cargado por el controlador
        [BsonIgnore]
        public Vuelo? Vuelo { get; set; }

        // Comprobante de check-in (pase de abordar académico, MOD-08)
        public bool TieneCheckIn => CheckIn?.Estado == "COMPLETADO";
        public string NumeroPase => CheckIn == null ? "" : "PB-" + CheckIn.IdSql.ToString("D6");

        // Clase CSS y texto del estado del asiento
        public string ClaseAsiento => Estado == "PENDIENTE" ? "seat-reservado" : (Estado == "CONFIRMADA" ? "seat-ocupado" : "seat-liberado");
        // Resultado de EvaluarCheckIn, cargado por el controlador del check-in
        [BsonIgnore]
        public string Elegibilidad { get; set; } = "";
        public bool EsElegible => Elegibilidad == "ELEGIBLE";
        public string ClaseElegibilidad => EsElegible ? "eleg-si"
            : (Elegibilidad.StartsWith("Registrado") ? "eleg-registrado"
            : (Elegibilidad.StartsWith("Aún no") ? "eleg-espera" : "eleg-no"));

        public string TextoEstadoAsiento => Estado == "PENDIENTE" ? "Reservado" : (Estado == "CONFIRMADA" ? "Ocupado" : "Liberado");

        // DP-12: devuelve "ELEGIBLE" o el texto que explica por qué no se puede hacer el check-in
        public string EvaluarCheckIn(Vuelo vuelo)
        {
            DateTime apertura = vuelo.Salida.AddHours(-AperturaCheckInHoras);
            DateTime cierre = vuelo.Salida.AddMinutes(-Reserva.CheckInCierreMin);
            DateTime ahora = DateTime.Now;

            if (CheckIn?.Estado == "COMPLETADO")
                return "Registrado el " + CheckIn.FechaRegistro.ToString("dd/MM/yyyy HH:mm");
            if (vuelo.Estado == "CANCELADO") return "Vuelo cancelado";
            if (Estado != "CONFIRMADA") return "Requiere compra pagada";
            if (ahora < apertura) return "Aún no habilitado (abre el " + apertura.ToString("dd/MM/yyyy HH:mm") + ")";
            if (ahora > cierre) return "Check-in cerrado";
            return "ELEGIBLE";
        }
    }
}
