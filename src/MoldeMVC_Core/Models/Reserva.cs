using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // UsuarioId = Id de AspNetUsers (SQL Server); no hay relación física entre las dos bases
    [BsonIgnoreExtraElements]
    public partial class Reserva
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public string? CodigoReserva { get; set; }
        public string UsuarioId { get; set; } = null!;
        public DateTime FechaCreacion { get; set; }
        public DateTime? FechaExpiracion { get; set; }
        public string Estado { get; set; } = "PENDIENTE";
    }
}
