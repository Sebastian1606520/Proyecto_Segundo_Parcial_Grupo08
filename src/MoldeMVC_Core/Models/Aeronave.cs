using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    [BsonIgnoreExtraElements]
    public partial class Aeronave
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public string Matricula { get; set; } = null!;
        public string Estado { get; set; } = "DISPONIBLE";

        public ModeloAeronave Modelo { get; set; } = new();
        public List<Asiento> Asientos { get; set; } = new();
    }

    [BsonIgnoreExtraElements]
    public class ModeloAeronave
    {
        public int IdSql { get; set; }
        public string Fabricante { get; set; } = null!;
        public string Nombre { get; set; } = null!;
        public int CapacidadAsientos { get; set; }
    }

    // Código = fila + lado (D derecho, I izquierdo). No existe 1I (puerta de acceso)
    [BsonIgnoreExtraElements]
    public partial class Asiento
    {
        public int NumeroAsiento { get; set; }
        public string Codigo { get; set; } = null!;
        public int Fila { get; set; }
        public string Lado { get; set; } = null!;
        public string Ubicacion { get; set; } = null!;
    }
}
