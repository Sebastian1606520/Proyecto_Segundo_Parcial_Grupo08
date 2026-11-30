using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    public partial class Compra
    {
        // Reserva de la compra. La carga ComprobanteController para la pantalla 16.
        [BsonIgnore]
        public Reserva? Reserva { get; set; }

        // Pago que se muestra en el comprobante: aprobado o reversado (reembolso simulado)
        public Pago? PagoVigente => Pagos.Where(p => p.Estado == "APROBADO" || p.Estado == "REVERSADO")
                                         .OrderBy(p => p.Estado == "APROBADO" ? 0 : 1)
                                         .ThenByDescending(p => p.FechaPago)
                                         .FirstOrDefault();

        // Datos del reporte de compras y pagos (pantalla 21)
        public decimal Aprobado => Pagos.Where(p => p.Estado == "APROBADO").Sum(p => p.Importe);
        public int Rechazos => Pagos.Count(p => p.Estado == "RECHAZADO");

        private Pago? UltimoPago => Pagos.OrderByDescending(p => p.FechaPago).FirstOrDefault();
        public string? UltimoPagoTexto => UltimoPago == null ? null : UltimoPago.Estado + " · " + UltimoPago.MarcaTarjeta + " **** " + UltimoPago.UltimosCuatroDigitos;
        public string? UltimoPagoOperacion => UltimoPago?.CodigoOperacion;

        // Conciliación: una compra pagada tiene aprobado su importe; las demás, nada aprobado
        public bool Cuadra => Estado == "PAGADA" ? Aprobado == Importe : Aprobado == 0;
    }

    public partial class Comprobante
    {
        [BsonIgnore]
        public Compra? Compra { get; set; }

        // Nombre visible de cada tipo de comprobante
        public string NombreTipo =>
            Tipo == "FACTURA" ? "Comprobante de venta académico"
            : (Tipo == "NOTA_CREDITO" ? "Nota de crédito académica" : "Confirmación");
    }
}