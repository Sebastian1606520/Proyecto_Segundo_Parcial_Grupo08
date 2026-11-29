using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // Compra con sus pagos simulados y comprobantes académicos embebidos
    [BsonIgnoreExtraElements]
    public partial class Compra
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }
        public int IdSql { get; set; }

        [BsonRepresentation(BsonType.ObjectId)]
        public string ReservaId { get; set; } = null!;

        public DateTime FechaCompra { get; set; }
        public decimal Importe { get; set; }
        public string Moneda { get; set; } = "USD";
        public string Estado { get; set; } = "PENDIENTE";
        public string ClaveIdempotencia { get; set; } = Guid.NewGuid().ToString();
        public List<Pago> Pagos { get; set; } = new();
        public List<Comprobante> Comprobantes { get; set; } = new();
    }

    // No se guarda el número completo, el código de seguridad ni la fecha de vencimiento
    [BsonIgnoreExtraElements]
    public class Pago
    {
        public int IdSql { get; set; }
        public DateTime FechaPago { get; set; }
        public decimal Importe { get; set; }
        public string Estado { get; set; } = "PENDIENTE";
        public string MetodoPago { get; set; } = null!;
        public string MarcaTarjeta { get; set; } = null!;
        public string UltimosCuatroDigitos { get; set; } = null!;
        public string? NombreTitular { get; set; }
        public string CodigoOperacion { get; set; } = null!;
        public bool EsSimulado { get; set; } = true;
        public string? MensajeResultado { get; set; }
    }

    [BsonIgnoreExtraElements]
    public partial class Comprobante
    {
        public int IdSql { get; set; }
        public string Tipo { get; set; } = null!;
        public string Numero { get; set; } = null!;
        public DateTime FechaEmision { get; set; }
        public string Estado { get; set; } = "EMITIDO";
    }
}
