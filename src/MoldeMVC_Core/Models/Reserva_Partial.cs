using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // 1. Metadata primero
    [ModelMetadataType(typeof(ReservaMetadata))]
    public partial class Reserva
    {
    }

    public class ReservaMetadata
    {
        [Display(Name = "Código de reserva")]
        public string? CodigoReserva { get; set; }

        [Display(Name = "Fecha de creación")]
        [DataType(DataType.DateTime)]
        public DateTime FechaCreacion { get; set; }

        [Display(Name = "Fecha de expiración")]
        [DataType(DataType.DateTime)]
        public DateTime? FechaExpiracion { get; set; }

        [Display(Name = "Estado de la reserva")]
        [Required(ErrorMessage = "El estado es obligatorio.")]
        public string Estado { get; set; } = null!;
    }

    // 2. Lógica de negocio de Reserva a continuación
    public partial class Reserva
    {
        public const int LimiteReembolsoHoras = 48;
        public const int RetencionReservaMin = 120;
        public const int CheckInCierreMin = 90;

        // Clase CSS del estado y estado de la compra para las vistas
        public string ClaseEstado => EstadoEfectivo == "PENDIENTE" ? "b-morado"
            : (EstadoEfectivo == "CONFIRMADA" ? "b-verde"
            : (EstadoEfectivo == "EXPIRADA" ? "b-ambar" : "b-gris"));

        public string EstadoCompra => Compra != null ? Compra.Estado : "";

        // DP-07 / RG-19: la retención dura 2 horas, con tope en el cierre del check-in.
        // Devuelve null si el vuelo sale tan pronto que ya no admite reservas.
        public static DateTime? CalcularExpiracion(List<Vuelo> tramos, DateTime ahora)
        {
            DateTime expiracion = ahora.AddMinutes(RetencionReservaMin);
            DateTime cierreCheckIn = tramos[0].Salida.AddMinutes(-CheckInCierreMin);
            if (cierreCheckIn < expiracion) expiracion = cierreCheckIn;
            if (expiracion <= ahora.AddMinutes(1)) return null;
            return expiracion;
        }

        // Datos relacionados (asignaciones → vuelos, compra). Los carga AerolineaMongoContext.CargarDetalleAsync
        [BsonIgnore]
        public List<Asignacion> Asignaciones { get; set; } = new();

        [BsonIgnore]
        public List<Vuelo> Tramos { get; set; } = new();

        [BsonIgnore]
        public Compra? Compra { get; set; }

        public string Codigo => CodigoReserva ?? "RV" + IdSql.ToString("D8");

        public bool EstaVencida => Estado == "PENDIENTE" && FechaExpiracion.HasValue && FechaExpiracion.Value < DateTime.Now;

        // DP-07: una pendiente con el plazo vencido se muestra como EXPIRADA
        public string EstadoEfectivo => EstaVencida ? "EXPIRADA" : Estado;

        public Vuelo? PrimerTramo => Tramos.FirstOrDefault();
        public Vuelo? UltimoTramo => Tramos.LastOrDefault();

        public string RutaTexto => PrimerTramo == null ? "—" : PrimerTramo.CiudadOrigen + " → " + UltimoTramo!.CiudadDestino;
        public string EscalaTexto => Tramos.Count > 1 ? "Con escala en " + PrimerTramo!.CiudadDestino : "Vuelo directo";
        public string FechaViaje => PrimerTramo?.FechaOperacion.ToString("dd/MM/yyyy") ?? "—";

        public int NumPasajeros => Asignaciones.Select(a => a.PasajeroId).Distinct().Count();
        public decimal ImporteTotal => Asignaciones.Sum(a => a.ImporteTramo);

        public bool TieneCheckIn => Asignaciones.Any(a => a.CheckIn?.Estado == "COMPLETADO");
        public bool PuedePagar => EstadoEfectivo == "PENDIENTE";

        // DP-08: se cancela una pendiente vigente o una confirmada sin check-in y con vuelo futuro
        public bool PuedeCancelar => PuedePagar
            || (EstadoEfectivo == "CONFIRMADA" && !TieneCheckIn && PrimerTramo != null && PrimerTramo.Salida > DateTime.Now);

        // DP-08: para cancelar una reserva pagada el motivo es obligatorio
        public bool RequiereMotivoCancelacion => Estado == "CONFIRMADA";

        public double HorasParaSalida => PrimerTramo == null ? 0 : (PrimerTramo.Salida - DateTime.Now).TotalHours;

        // Devuelve el motivo por el que no se puede cancelar, o null si se puede
        public string? MotivoNoCancelable()
        {
            if (PrimerTramo == null) return "La reserva no tiene tramos asociados.";
            if (Estado == "CANCELADA") return "La reserva ya se encuentra cancelada.";
            if (EstaVencida || Estado == "EXPIRADA") return "La reserva expiró; sus asientos ya fueron liberados.";
            if (HorasParaSalida <= 0) return "El vuelo ya salió; la reserva no puede cancelarse.";
            if (TieneCheckIn) return "La reserva tiene check-in completado; ya no puede cancelarse.";
            return null;
        }

        public bool CancelacionConReembolso => Estado == "CONFIRMADA" && HorasParaSalida >= LimiteReembolsoHoras;
    }
}