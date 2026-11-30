using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    [BsonIgnoreExtraElements]
    public partial class Ruta
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public AeropuertoResumen Origen { get; set; } = null!;
        public AeropuertoResumen Destino { get; set; } = null!;
        public decimal TarifaReferencial { get; set; }

        public bool Activa { get; set; } = true;
        public List<Frecuencia> Frecuencias { get; set; } = new();
    }

    // Día y horario aprobados. DiaSemana: 1 = lunes ... 7 = domingo
    [BsonIgnoreExtraElements]
    public partial class Frecuencia
    {
        public int IdSql { get; set; }
        public int DiaSemana { get; set; }
        public string HoraSalida { get; set; } = null!;
        public string HoraLlegada { get; set; } = null!;
        public bool Activa { get; set; } = true;
    }
}
