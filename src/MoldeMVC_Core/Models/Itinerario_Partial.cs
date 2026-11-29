using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // Referencia que no se guarda en Mongo; la carga el controlador al armar el itinerario
    public partial class Tramo
    {
        [BsonIgnore]
        public Vuelo? Vuelo { get; set; }

        // Tiempo de espera hasta el siguiente tramo, calculado por el controlador
        [BsonIgnore]
        public string Espera { get; set; } = "—";
    }
}
