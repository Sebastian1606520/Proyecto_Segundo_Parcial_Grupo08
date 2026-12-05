using MoldeMVC_Core.Models;
using MoldeMVC_Core.Pruebas.Infraestructura;
using MoldeMVC_Core.Utilitario.Validaciones;

namespace MoldeMVC_Core.Pruebas.Unitarias
{
    // Enunciado 13.3: pruebas unitarias sobre la lógica de las clases parciales (sin base de datos)
    public class PruebasUnitarias
    {
        private static AeropuertoResumen Aeropuerto(string iata) =>
            new AeropuertoResumen { AeropuertoId = iata, CodigoIATA = iata, Nombre = "Aeropuerto " + iata, Localidad = iata };

        private static Vuelo CrearVuelo(int idSql, DateTime fecha, string origen, string destino, string sale, string llega, string? matricula = "AV-01")
        {
            int dia = fecha.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)fecha.DayOfWeek;
            return new Vuelo
            {
                Id = "vuelo" + idSql,
                IdSql = idSql,
                FechaOperacion = fecha.Date,
                Estado = "PROGRAMADO",
                Ruta = new RutaVuelo { RutaId = origen + destino, TarifaReferencial = 450m, Origen = Aeropuerto(origen), Destino = Aeropuerto(destino) },
                Frecuencia = new Frecuencia { IdSql = idSql, DiaSemana = dia, HoraSalida = sale, HoraLlegada = llega, Activa = true },
                Aeronave = matricula == null ? null
                    : new AeronaveVuelo { AeronaveId = matricula, Matricula = matricula, Modelo = "Phenom 300E", Fabricante = "Embraer", CapacidadAsientos = 7 }
            };
        }

        private static Vuelo VueloFuturo() => CrearVuelo(1, DateTime.Today.AddDays(10), "UIO", "GYE", "09:00:00", "10:00:00");

        // PU-01 Capacidad de aeronave: una ocupación superior a siete es rechazada
        [Fact]
        [Trait("Caso", "PU-01")]
        public void PU01_CapacidadDeAeronave_OcupacionSuperiorASieteRechazada()
        {
            Vuelo vuelo = VueloFuturo();
            Assert.Equal(Vuelo.CapacidadMaximaVIP, vuelo.Capacidad);
            Assert.True(vuelo.EsVendible(7));
            Assert.False(vuelo.EsVendible(8));

            vuelo.Ocupaciones = Enumerable.Range(1, 7)
                .Select(n => new Asignacion { NumeroAsiento = n, Estado = "CONFIRMADA" })
                .ToList();

            Assert.Equal(0, vuelo.AsientosDisponibles);
            Assert.False(vuelo.EsVendible(1));
        }

        // PU-03 Continuidad de tramos: si el destino no coincide con el origen del siguiente tramo, se rechaza
        [Fact]
        [Trait("Caso", "PU-03")]
        public void PU03_ContinuidadDeTramos_ConexionSinContinuidadRechazada()
        {
            DateTime fecha = DateTime.Today.AddDays(12);
            Vuelo primero = CrearVuelo(1, fecha, "UIO", "GYE", "09:00:00", "10:00:00");
            Vuelo sinContinuidad = CrearVuelo(2, fecha, "UIO", "MEC", "11:00:00", "12:00:00");
            Vuelo conContinuidad = CrearVuelo(3, fecha, "GYE", "UIO", "11:00:00", "12:00:00");

            List<string[]> rechazo = Vuelo.BuscarConflictos(new List<Vuelo> { primero, sinContinuidad });
            Assert.Contains(rechazo, c => c[0] == "CONFLICTO" && c[1].Contains("termina"));

            Assert.Empty(Vuelo.BuscarConflictos(new List<Vuelo> { primero, conContinuidad }));

            // Itinerario dominical de Galápagos al que le falta el tramo GYE → GPS
            DateTime domingo = DatosPrueba.FechaLibre(DayOfWeek.Sunday);
            Vuelo tramo1 = CrearVuelo(4, domingo, "UIO", "GYE", "09:00:00", "10:00:00");
            Vuelo tramoQueNoConecta = CrearVuelo(5, domingo, "MEC", "GPS", "11:00:00", "13:00:00");
            Assert.Null(Vuelo.TramosDelItinerario(tramo1, new List<Vuelo> { tramo1, tramoQueNoConecta }));
        }

        // PU-05 Estado de reserva: una transición no permitida deja el estado consistente
        [Fact]
        [Trait("Caso", "PU-05")]
        public void PU05_EstadoDeReserva_TransicionNoPermitida()
        {
            Vuelo vuelo = VueloFuturo();

            var cancelada = new Reserva { UsuarioId = "u", Estado = "CANCELADA", Tramos = new List<Vuelo> { vuelo } };
            Assert.False(cancelada.PuedePagar);
            Assert.False(cancelada.PuedeCancelar);
            Assert.Equal("La reserva ya se encuentra cancelada.", cancelada.MotivoNoCancelable());
            Assert.Equal("CANCELADA", cancelada.EstadoEfectivo);

            var vencida = new Reserva { UsuarioId = "u", Estado = "PENDIENTE", FechaExpiracion = DateTime.Now.AddMinutes(-5), Tramos = new List<Vuelo> { vuelo } };
            Assert.Equal("EXPIRADA", vencida.EstadoEfectivo);
            Assert.False(vencida.PuedePagar);
            Assert.NotNull(vencida.MotivoNoCancelable());

            var conCheckIn = new Reserva
            {
                UsuarioId = "u",
                Estado = "CONFIRMADA",
                Tramos = new List<Vuelo> { vuelo },
                Asignaciones = new List<Asignacion> { new Asignacion { Estado = "CONFIRMADA", CheckIn = new CheckIn { Estado = "COMPLETADO" } } }
            };
            Assert.False(conCheckIn.PuedeCancelar);
            Assert.Contains("check-in", conCheckIn.MotivoNoCancelable());

            // Control: una pendiente vigente sí puede pagarse
            var vigente = new Reserva { UsuarioId = "u", Estado = "PENDIENTE", FechaExpiracion = DateTime.Now.AddHours(1), Tramos = new List<Vuelo> { vuelo } };
            Assert.True(vigente.PuedePagar);
        }

        // PU-06 Estado de pago: un pago rechazado no se presenta como pagado
        [Fact]
        [Trait("Caso", "PU-06")]
        public void PU06_EstadoDePago_RechazadoNoSePresentaComoPagado()
        {
            var compra = new Compra
            {
                ReservaId = "r",
                Importe = 450m,
                Estado = "PENDIENTE",
                Pagos = new List<Pago>
                {
                    new Pago { Estado = "RECHAZADO", Importe = 450m, MetodoPago = "TARJETA_CREDITO", MarcaTarjeta = "VISA",
                               UltimosCuatroDigitos = "0000", CodigoOperacion = "SIM-RV00000001-01" }
                }
            };

            Assert.Null(compra.PagoVigente);
            Assert.Equal(0m, compra.Aprobado);
            Assert.Equal(1, compra.Rechazos);

            // Si alguien marcara la compra como PAGADA con solo un pago rechazado, la compra no cuadra
            compra.Estado = "PAGADA";
            Assert.False(compra.Cuadra);
        }

        // PU-08 Validación de datos: campos obligatorios ausentes informan el error
        [Fact]
        [Trait("Caso", "PU-08")]
        public void PU08_ValidacionDeDatos_CamposObligatoriosAusentes()
        {
            Pasajero sinNombres = DatosPrueba.PasajeroFormulario("", "Prueba", "1710034065");
            Assert.Equal("Pasajero 1: los nombres son obligatorios y solo admiten letras y espacios.", sinNombres.ValidarDatosCompletos(1));

            Pasajero sinApellidos = DatosPrueba.PasajeroFormulario("Ana", "  ", "1710034065");
            Assert.Equal("Pasajero 2: los apellidos son obligatorios y solo admiten letras y espacios.", sinApellidos.ValidarDatosCompletos(2));

            Pasajero sinDocumento = DatosPrueba.PasajeroFormulario("Ana", "Prueba", "");
            Assert.Equal("Pasajero 1: la cédula ingresada no es válida.", sinDocumento.ValidarDatosCompletos(1));

            Pasajero completo = DatosPrueba.PasajeroFormulario("Ana", "Prueba", "1710034065");
            Assert.Null(completo.ValidarDatosCompletos(1));
        }

        // PU-08 (cédula): validación adicional en su propia clase
        [Theory]
        [Trait("Caso", "PU-08")]
        [InlineData("1710034065", true)]
        [InlineData("0912345675", true)]
        [InlineData("1710034066", false)]   // dígito verificador incorrecto
        [InlineData("9910034065", false)]   // provincia inexistente
        [InlineData("1790034065", false)]   // tercer dígito no corresponde a persona natural
        [InlineData("171003406", false)]    // nueve dígitos
        [InlineData("", false)]
        public void PU08_ValidacionDeDatos_Cedula(string cedula, bool esperado)
        {
            Assert.Equal(esperado, Cedula.EsValida(cedula));
        }
    }
}
