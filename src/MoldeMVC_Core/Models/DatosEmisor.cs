using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    [BsonIgnoreExtraElements]
    public class DatosEmisor
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = null!;
        public int IdSql { get; set; }
        public string NombreComercial { get; set; } = null!;
        public string Identificacion { get; set; } = null!;
        public string Direccion { get; set; } = null!;
        public string? Telefono { get; set; }
        public string? Correo { get; set; }
        public string LeyendaComprobante { get; set; } = null!;
    }
}
