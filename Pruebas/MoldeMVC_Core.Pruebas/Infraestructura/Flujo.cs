using Microsoft.AspNetCore.Mvc;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Pruebas.Infraestructura
{
    // Recorre las pantallas del cliente llamando a las acciones reales de los controladores
    public static class Flujo
    {
        // Pantallas 8 y 9: elige asientos y registra pasajeros; la sesión queda lista para confirmar (pantalla 10)
        public static async Task<SesionMemoria> PrepararReservaAsync(EntornoMongo e, string usuario, Vuelo vuelo, List<int> asientos)
        {
            var sesion = new SesionMemoria();

            var pantalla8 = await e.ControladorAsync<ReservaController>(usuario, sesion);
            var r8 = await pantalla8.SeleccionAsiento(vuelo.Id!, asientos.Count, asientos, new List<int>());
            Assert.Equal("Pasajeros", Assert.IsType<RedirectToActionResult>(r8).ActionName);

            var pasajeros = asientos.Select((a, i) => DatosPrueba.PasajeroFormulario("Ana", "Prueba " + (char)('A' + i))).ToList();
            var pantalla9 = await e.ControladorAsync<ReservaController>(usuario, sesion);
            var r9 = await pantalla9.Pasajeros(pasajeros);
            Assert.Equal("Confirmar", Assert.IsType<RedirectToActionResult>(r9).ActionName);
            return sesion;
        }

        // Pantalla 10: «Confirmar reserva» (el counter indica el correo del cliente)
        public static async Task<IActionResult> ConfirmarAsync(EntornoMongo e, string usuario, SesionMemoria sesion, string? correoCliente = null)
        {
            var pantalla10 = await e.ControladorAsync<ReservaController>(usuario, sesion);
            return await pantalla10.Confirmar(true, "Reservar", correoCliente);
        }

        // Reserva completa por las pantallas 8, 9 y 10. Devuelve el id de la reserva creada
        public static async Task<string> ReservarAsync(EntornoMongo e, string usuario, Vuelo vuelo, params int[] asientos)
        {
            var sesion = await PrepararReservaAsync(e, usuario, vuelo, asientos.ToList());
            var resultado = await ConfirmarAsync(e, usuario, sesion);
            return IdReserva(resultado) ?? throw new InvalidOperationException("No se creó la reserva de prueba.");
        }

        // Id de la reserva cuando la confirmación terminó bien (redirige a Compra/Confirmacion o Compra/Pagar)
        public static string? IdReserva(IActionResult resultado)
        {
            return resultado is RedirectToActionResult r && r.ControllerName == "Compra"
                ? r.RouteValues?["id"]?.ToString()
                : null;
        }

        // Pantalla 11: pago simulado con tarjeta (número terminado en 0000 = rechazo simulado, DP-06)
        public static async Task<IActionResult> PagarAsync(EntornoMongo e, string usuario, string reservaId, string numeroTarjeta = "4111111111111111")
        {
            var pantalla11 = await e.ControladorAsync<CompraController>(usuario);
            return await pantalla11.Pagar(reservaId, "TARJETA_CREDITO", "VISA", numeroTarjeta, "ANA PRUEBA", "12/30", "123");
        }

        public static string? Mensaje(Controller controlador, string clave) => controlador.TempData.Peek(clave) as string;

        public static List<string> Errores(Controller controlador) =>
            controlador.ModelState.Values.SelectMany(v => v.Errors).Select(x => x.ErrorMessage).ToList();

        // Errores del formulario más el mensaje que la pantalla muestra arriba (TempData["Error"])
        public static List<string> ErroresYMensaje(Controller controlador)
        {
            var lista = Errores(controlador);
            string? mensaje = Mensaje(controlador, "Error");
            if (mensaje != null) lista.Add(mensaje);
            return lista;
        }
    }
}
