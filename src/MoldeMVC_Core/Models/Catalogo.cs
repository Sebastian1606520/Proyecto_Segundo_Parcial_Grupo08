using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // Los 14 catálogos de SQL (estados, monedas, marcas...) en una sola colección
    [BsonIgnoreExtraElements]
    public class Catalogo
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = null!;
        public string Tipo { get; set; } = null!;
        public string Codigo { get; set; } = null!;
        public string Descripcion { get; set; } = null!;
        public bool? OcupaInventario { get; set; }
        public string? EstadoVisual { get; set; }
        public bool? Activo { get; set; }
        public bool? Activa { get; set; }
        public int? LongitudNumero { get; set; }
        public int? LongitudCodigoSeguridad { get; set; }
        public string? PrefijosReferencia { get; set; }
        public string? RutaLogo { get; set; }
    }
}
