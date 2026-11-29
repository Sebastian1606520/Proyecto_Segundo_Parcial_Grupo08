using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    public partial class Ruta
    {
      
    }

    public partial class Frecuencia
    {
        public static readonly string[] Dias = { "", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado", "Domingo" };

        // Referencia que no se guarda en Mongo; la carga el controlador para las pantallas 18 y 19
        [BsonIgnore]
        public Ruta? Ruta { get; set; }

        public string DiaTexto => DiaSemana >= 1 && DiaSemana <= 7 ? Dias[DiaSemana] : "";

        // "09:00:00" → "09:00"
        public string Horario => HoraSalida.Substring(0, 5) + " – " + HoraLlegada.Substring(0, 5);
    }
}