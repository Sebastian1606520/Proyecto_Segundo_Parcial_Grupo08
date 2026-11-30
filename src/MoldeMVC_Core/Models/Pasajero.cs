using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // Persona que viaja (no es el usuario de Identity que hace la reserva)
    [BsonIgnoreExtraElements]
    public partial class Pasajero
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }
        public int IdSql { get; set; }

        public TipoDocumento TipoDocumento { get; set; } = new();
        public string NumeroDocumento { get; set; } = null!;
        public string Nombres { get; set; } = null!;
        public string Apellidos { get; set; } = null!;
        public DateTime? FechaNacimiento { get; set; }
        public string? Correo { get; set; }
        public string? Telefono { get; set; }

        public DateTime FechaRegistro { get; set; }
    }

    [BsonIgnoreExtraElements]
    public partial class TipoDocumento
    {
        public string Codigo { get; set; } = "CEDULA";
        public string Descripcion { get; set; } = "Cédula de identidad";
    }
}
