using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // 1. Metadata primero
    [ModelMetadataType(typeof(RutaMetadata))]
    public partial class Ruta
    {
    }

    public class RutaMetadata
    {
        [Display(Name = "Tarifa referencial (USD)")]
        [Range(0, 100000, ErrorMessage = "La tarifa no puede ser negativa.")]
        public decimal TarifaReferencial { get; set; }

        [Display(Name = "Activa")]
        public bool Activa { get; set; }
    }

    // 2. Lógica de Frecuencia a continuación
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