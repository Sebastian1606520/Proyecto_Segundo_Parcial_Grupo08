using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    [BsonIgnoreExtraElements]
    public partial class Aeropuerto
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public string CodigoIATA { get; set; } = null!;
        public string Nombre { get; set; } = null!;
        public string Localidad { get; set; } = null!;

        public bool Activo { get; set; } = true;
    }

    // Copia resumida del aeropuerto que va dentro de rutas y vuelos
    [BsonIgnoreExtraElements]
    public class AeropuertoResumen
    {
        [BsonRepresentation(BsonType.ObjectId)]
        public string AeropuertoId { get; set; } = null!;
        public string CodigoIATA { get; set; } = null!;
        public string Nombre { get; set; } = null!;
        public string Localidad { get; set; } = null!;
    }
}
