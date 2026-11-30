using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // Asiento de un pasajero en un vuelo de una reserva (ReservaPasajeroVuelo + CheckIn en SQL)
    [BsonIgnoreExtraElements]
    public partial class Asignacion
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }
        public int IdSql { get; set; }

        [BsonRepresentation(BsonType.ObjectId)]
        public string ReservaId { get; set; } = null!;

        [BsonRepresentation(BsonType.ObjectId)]
        public string PasajeroId { get; set; } = null!;

        [BsonRepresentation(BsonType.ObjectId)]
        public string VueloId { get; set; } = null!;

        public int NumeroAsiento { get; set; }
        public decimal ImporteTramo { get; set; }
        public string Estado { get; set; } = "PENDIENTE";
        public DateTime FechaAsignacion { get; set; }
        public CheckIn? CheckIn { get; set; }
    }

    [BsonIgnoreExtraElements]
    public class CheckIn
    {
        public int IdSql { get; set; }
        public DateTime FechaRegistro { get; set; }
        public string Estado { get; set; } = "COMPLETADO";
    }
}
