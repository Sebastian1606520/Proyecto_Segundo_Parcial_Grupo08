using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    [BsonIgnoreExtraElements]
    public class Itinerario
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public string Referencia { get; set; } = null!;
        public string Nombre { get; set; } = null!;
        public string Estado { get; set; } = "ACTIVO";
        public List<Tramo> Tramos { get; set; } = new();
    }

    [BsonIgnoreExtraElements]
    public partial class Tramo
    {
        public int IdSql { get; set; }
        public int Orden { get; set; }

        [BsonRepresentation(BsonType.ObjectId)]
        public string VueloId { get; set; } = null!;
    }
}
