using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // Una frecuencia en una fecha concreta. Ruta, horario y aeronave van embebidos
    [BsonIgnoreExtraElements]
    public partial class Vuelo
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public DateTime FechaOperacion { get; set; }

        public string Estado { get; set; } = "PROGRAMADO";
        public RutaVuelo Ruta { get; set; } = null!;
        public Frecuencia Frecuencia { get; set; } = null!;
        public AeronaveVuelo? Aeronave { get; set; }
    }

    [BsonIgnoreExtraElements]
    public class RutaVuelo
    {
        [BsonRepresentation(BsonType.ObjectId)]
        public string RutaId { get; set; } = null!;
        public decimal TarifaReferencial { get; set; }
        public AeropuertoResumen Origen { get; set; } = null!;
        public AeropuertoResumen Destino { get; set; } = null!;
    }

    [BsonIgnoreExtraElements]
    public class AeronaveVuelo
    {
        [BsonRepresentation(BsonType.ObjectId)]
        public string AeronaveId { get; set; } = null!;
        public string Matricula { get; set; } = null!;
        public string Modelo { get; set; } = null!;
        public string Fabricante { get; set; } = null!;
        public int CapacidadAsientos { get; set; }
    }
}
