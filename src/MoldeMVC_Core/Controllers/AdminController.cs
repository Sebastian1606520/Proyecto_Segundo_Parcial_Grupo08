using MoldeMVC_Core.Utilitario.Permisos;
using MoldeMVC_Core.Models.Utilitario;
using MongoDB.Bson;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Utilitario.Roles;
using MoldeMVC_Core.Utilitario.Calculos;

namespace MoldeMVC_Core.Controllers
{
    // Área administrativa (pantallas 17 a 21). Cada acción valida el rol en el servidor.
    [Authorize]
    public class AdminController : Controller
    {
        private const string Administrativos = "Superusuario,Administrador";

        private readonly AerolineaMongoContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public AdminController(AerolineaMongoContext context,
                               UserManager<IdentityUser> userManager, RoleManager<IdentityRole> roleManager)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        private bool EsAdministrativo() => User.IsInRole("Administrador") || User.IsInRole("Superusuario");

        private async Task<SelectList> RutasListaAsync(string? rutaId)
        {
            var rutas = await _context.Rutas.Find(_ => true).ToListAsync();
            return new SelectList(rutas.Select(r => new { r.Id, Texto = r.Origen.CodigoIATA + " → " + r.Destino.CodigoIATA }), "Id", "Texto", rutaId);
        }

        // ===================== Pantalla 17: panel y dashboard (MOD-12) =====================

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            ViewBag.SinPermiso = !EsAdministrativo();
            ViewBag.EsSuperUsuario = EsAdministrativo() && User.IsInRole("Superusuario");
            if (!EsAdministrativo()) return View();

            // Mantenimientos (CRUD) que el rol puede ver
            List<string[]> mantenimientos = new List<string[]>();
            foreach (string[] m in ModulosSistema.Mantenimientos)
            {
                if (await PermisosRol.TienePermisoAsync(User, _roleManager, m[1], AccionesPermiso.Ver)) mantenimientos.Add(m);
            }
            ViewBag.Mantenimientos = mantenimientos;

            var hoy = Fechas.Hoy;
            var proximos = await _context.Vuelos
                .Find(v => v.FechaOperacion >= hoy && v.FechaOperacion <= hoy.AddDays(7) && v.Estado != "CANCELADO" && v.Aeronave != null)
                .ToListAsync();
            await _context.CargarOcupacionesAsync(proximos);
            int totales = proximos.Sum(v => v.Capacidad);
            int ocupados = proximos.Sum(v => v.AsientosOcupados);

            var reservas = await _context.Reservas.Find(r => r.Estado == "PENDIENTE" || r.Estado == "CONFIRMADA").ToListAsync();
            await _context.CargarDetalleAsync(reservas);

            var recientes = await _context.Compras.Find(c => c.Estado == "PAGADA" && c.FechaCompra >= hoy.AddDays(-7)).ToListAsync();
            var flota = await _context.Aeronaves.Find(_ => true).ToListAsync();

            ViewBag.AsientosTotales = totales;
            ViewBag.AsientosOcupados = ocupados;
            ViewBag.Ocupacion = totales == 0 ? 0 : (int)Math.Round(100.0 * ocupados / totales);
            ViewBag.ReservasActivas = reservas.Count(r => r.EstadoEfectivo != "EXPIRADA" && r.PrimerTramo != null && r.PrimerTramo.Salida > DateTime.Now);
            ViewBag.ComprasRecientes = recientes.Count;
            ViewBag.ImporteReciente = recientes.Sum(c => c.Importe);
            ViewBag.FlotaTotal = flota.Count;
            ViewBag.FlotaDisponible = flota.Count(a => a.Estado == "DISPONIBLE");
            return View();
        }

        // ===================== Pantalla 18: vuelos e itinerarios =====================

        [HttpGet]
        [Authorize(Roles = Administrativos)]
        public async Task<IActionResult> Vuelos(string? tab, DateTime? desde, DateTime? hasta, string? rutaId, string? estado, string? editar, bool conflictos = false)
        {
            desde = Fechas.ParaMongo(desde);
            hasta = Fechas.ParaMongo(hasta);
            if (!ObjectId.TryParse(rutaId, out _)) rutaId = null;
            if (!ObjectId.TryParse(editar, out _)) editar = null;
            tab = tab == "frecuencias" || tab == "itinerarios" ? tab : "vuelos";
            var fDesde = (desde ?? Fechas.Hoy).Date;
            var fHasta = (hasta ?? Fechas.Hoy.AddDays(13)).Date;
            if (fHasta < fDesde)
            {
                ViewBag.ErrorFiltro = "La fecha «Hasta» no puede ser anterior a la fecha «Desde».";
                fHasta = fDesde.AddDays(13);
            }
            if ((fHasta - fDesde).TotalDays > 366)
            {
                ViewBag.ErrorFiltro = "El rango no puede superar 366 días.";
                fHasta = fDesde.AddDays(366);
            }

            var delRango = await _context.Vuelos.Find(v => v.FechaOperacion >= fDesde && v.FechaOperacion <= fHasta).ToListAsync();
            var vuelos = delRango
                .Where(v => string.IsNullOrEmpty(rutaId) || v.Ruta.RutaId == rutaId)
                .Where(v => string.IsNullOrEmpty(estado) || v.Estado == estado)
                .OrderBy(v => v.Salida)
                .ToList();

            await _context.CargarOcupacionesAsync(vuelos);
            ViewBag.Ocupados = vuelos.ToDictionary(v => v.Id!, v => v.AsientosOcupados);

            // Los conflictos se revisan sobre todos los vuelos del rango, sin filtros de ruta o estado
            if (conflictos) ViewBag.Conflictos = Vuelo.BuscarConflictos(delRango);

            if (!string.IsNullOrEmpty(editar))
            {
                var vueloEditar = await _context.Vuelos.Find(v => v.Id == editar).FirstOrDefaultAsync();
                if (vueloEditar != null)
                {
                    var aeronaves = await _context.Aeronaves.Find(_ => true).SortBy(a => a.Matricula).ToListAsync();
                    ViewBag.VueloEditar = vueloEditar;
                    ViewBag.VueloEditarId = vueloEditar.Id;
                    ViewBag.AeronavesLista = new SelectList(
                        aeronaves.Select(a => new { a.Id, Texto = a.Matricula + (a.Estado == "DISPONIBLE" ? "" : " (no disponible)") }),
                        "Id", "Texto", vueloEditar.Aeronave?.AeronaveId);
                    ViewBag.EstadosLista = new SelectList(await _context.CatalogoAsync("EstadoVuelo"), "Codigo", "Descripcion", vueloEditar.Estado);
                }
            }

            if (tab == "frecuencias")
            {
                var rutas = await _context.Rutas.Find(_ => true).ToListAsync();
                foreach (var r in rutas)
                {
                    foreach (var f in r.Frecuencias) f.Ruta = r;
                }
                ViewBag.Frecuencias = rutas.SelectMany(r => r.Frecuencias).OrderBy(f => f.DiaSemana).ThenBy(f => f.HoraSalida).ToList();
            }

            if (tab == "itinerarios")
            {
                // Itinerarios que tienen tramos en el rango
                var porId = delRango.ToDictionary(v => v.Id!);
                var ids = porId.Keys.ToList();
                var itinerarios = await _context.Itinerarios.Find(i => i.Tramos.Any(t => ids.Contains(t.VueloId))).ToListAsync();
                foreach (var it in itinerarios)
                {
                    foreach (var t in it.Tramos) t.Vuelo = porId.GetValueOrDefault(t.VueloId);
                    it.Tramos.RemoveAll(t => t.Vuelo == null);
                    it.Tramos = it.Tramos.OrderBy(t => t.Orden).ToList();
                    for (int i = 0; i < it.Tramos.Count - 1; i++)
                    {
                        Vuelo actual = it.Tramos[i].Vuelo!;
                        Vuelo sig = it.Tramos[i + 1].Vuelo!;
                        if (sig.FechaOperacion == actual.FechaOperacion)
                            it.Tramos[i].Espera = (sig.HoraSalida - actual.HoraLlegada).TotalMinutes + " min en " + actual.CodigoDestino;
                    }
                }
                ViewBag.Itinerarios = itinerarios.OrderBy(i => i.Tramos.Min(t => t.Vuelo!.FechaOperacion)).ToList();
            }

            ViewBag.RutasLista = await RutasListaAsync(rutaId);
            ViewBag.EstadosFiltro = new SelectList(await _context.CatalogoAsync("EstadoVuelo"), "Codigo", "Descripcion", estado);
            ViewBag.Tab = tab;
            ViewBag.Desde = fDesde.ToString("yyyy-MM-dd");
            ViewBag.Hasta = fHasta.ToString("yyyy-MM-dd");
            ViewBag.RutaId = rutaId;
            ViewBag.Estado = estado ?? "";
            ViewBag.MostrarConflictos = conflictos;
            return View(vuelos);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Administrativos)]
        public async Task<IActionResult> EditarVuelo(string vueloId, string? aeronaveId, string? estadoVueloCodigo, string? desde, string? hasta)
        {
            if (!ObjectId.TryParse(vueloId, out _)) return NotFound();
            if (!ObjectId.TryParse(aeronaveId, out _)) aeronaveId = null;
            string? error = await _context.ActualizarVueloAsync(vueloId, aeronaveId, estadoVueloCodigo);
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Vuelos), new { desde, hasta, editar = vueloId });
            }
            TempData["Exito"] = estadoVueloCodigo == "CANCELADO"
                ? "Vuelo cancelado. Revise las reservas afectadas en la pantalla de gestión."
                : "Cambios guardados en el vuelo.";
            return RedirectToAction(nameof(Vuelos), new { desde, hasta });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Administrativos)]
        public async Task<IActionResult> GenerarVuelos(DateTime? desde, DateTime? hasta)
        {
            desde = Fechas.ParaMongo(desde);
            hasta = Fechas.ParaMongo(hasta);
            string? fDesde = desde?.ToString("yyyy-MM-dd");
            string? fHasta = hasta?.ToString("yyyy-MM-dd");
            if (desde == null || hasta == null || hasta < desde || (hasta.Value - desde.Value).TotalDays > 365)
            {
                TempData["Error"] = "Indique un rango de fechas válido (máximo 366 días) para generar vuelos.";
                return RedirectToAction(nameof(Vuelos), new { desde = fDesde, hasta = fHasta });
            }

            // Reemplaza a usp_GenerarVuelos. La aeronave sigue el plan base de DP-02:
            // AV-01 lunes, miércoles y viernes · AV-02 martes, jueves y sábado · AV-03 domingo
            List<Ruta> rutas = await _context.Rutas.Find(r => r.Activa).ToListAsync();
            List<Aeronave> aeronaves = await _context.Aeronaves.Find(_ => true).ToListAsync();
            List<Vuelo> existentes = await _context.Vuelos
                .Find(v => v.FechaOperacion >= desde.Value.Date && v.FechaOperacion <= hasta.Value.Date)
                .ToListAsync();

            int siguienteId = await _context.SiguienteIdAsync(_context.Vuelos, x => x.IdSql);
            List<Vuelo> nuevos = new List<Vuelo>();

            for (DateTime fecha = desde.Value.Date; fecha <= hasta.Value.Date; fecha = fecha.AddDays(1))
            {
                int dia = fecha.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)fecha.DayOfWeek;
                foreach (Ruta ruta in rutas)
                {
                    foreach (Frecuencia frecuencia in ruta.Frecuencias.Where(f => f.Activa && f.DiaSemana == dia))
                    {
                        if (existentes.Any(e => e.FechaOperacion.Date == fecha && e.Frecuencia.IdSql == frecuencia.IdSql))
                            continue;

                        string matricula = dia == 7 ? "AV-03" : dia % 2 == 1 ? "AV-01" : "AV-02";
                        Aeronave? aeronave = aeronaves.FirstOrDefault(a => a.Matricula == matricula && a.Estado == "DISPONIBLE");

                        nuevos.Add(new Vuelo
                        {
                            IdSql = siguienteId++,
                            FechaOperacion = fecha,
                            Estado = "PROGRAMADO",
                            Ruta = new RutaVuelo
                            {
                                RutaId = ruta.Id!,
                                TarifaReferencial = ruta.TarifaReferencial,
                                Origen = ruta.Origen,
                                Destino = ruta.Destino
                            },
                            Frecuencia = frecuencia,
                            Aeronave = aeronave == null ? null : Vuelo.EmbeberAeronave(aeronave)
                        });
                    }
                }
            }

            if (nuevos.Count == 0)
            {
                TempData["Exito"] = "No se generaron vuelos nuevos: el rango ya estaba programado.";
            }
            else
            {
                await _context.Vuelos.InsertManyAsync(nuevos);
                TempData["Exito"] = "Se generaron " + nuevos.Count + " vuelos con la aeronave del plan base (DP-02).";
            }
            return RedirectToAction(nameof(Vuelos), new { desde = fDesde, hasta = fHasta });
        }

        // ===================== Pantalla 19: aeronaves =====================

        [HttpGet]
        [Authorize(Roles = Administrativos)]
        public async Task<IActionResult> Aeronaves(string? id, bool editar = false)
        {
            if (!ObjectId.TryParse(id, out _)) id = null;
            var hoy = Fechas.Hoy;
            var aeronaves = await _context.Aeronaves.Find(_ => true).SortBy(a => a.Matricula).ToListAsync();
            var futuros = await _context.Vuelos
                .Find(v => v.Aeronave != null && v.FechaOperacion >= hoy && v.Estado != "CANCELADO")
                .ToListAsync();

            ViewBag.Proximos = aeronaves.ToDictionary(a => a.Id!,
                a => futuros.Count(v => v.Estado != "COMPLETADO" && v.Aeronave!.AeronaveId == a.Id));

            Aeronave? seleccionada = null;
            if (!string.IsNullOrEmpty(id))
            {
                seleccionada = aeronaves.FirstOrDefault(a => a.Id == id);
                if (seleccionada == null)
                {
                    TempData["Error"] = "La aeronave solicitada no existe.";
                    return RedirectToAction(nameof(Aeronaves));
                }

                ViewBag.Asientos = seleccionada.Asientos.OrderBy(s => s.Fila).ThenBy(s => s.Lado).ToList();
                // Cabina por filas: [izquierdo, derecho] (null = puerta o espacio vacío)
                ViewBag.FilasCabina = Enumerable.Range(1, 4)
                    .Select(f => new[] { seleccionada.Asientos.FirstOrDefault(s => s.Fila == f && s.Lado == "I"),
                                         seleccionada.Asientos.FirstOrDefault(s => s.Fila == f && s.Lado == "D") })
                    .ToList();
                ViewBag.Asignaciones = futuros.Where(v => v.Aeronave!.AeronaveId == id).OrderBy(v => v.Salida).ToList();

                if (editar)
                {
                    var modelos = aeronaves.Select(a => a.Modelo).GroupBy(m => m.IdSql).Select(g => g.First());
                    ViewBag.ModelosLista = new SelectList(modelos.Select(m => new { m.IdSql, Texto = m.Fabricante + " " + m.Nombre }), "IdSql", "Texto", seleccionada.Modelo.IdSql);
                    ViewBag.EstadosLista = new SelectList(await _context.CatalogoAsync("EstadoAeronave"), "Codigo", "Descripcion", seleccionada.Estado);
                }
            }

            ViewBag.Seleccionada = seleccionada;
            ViewBag.SeleccionadaId = seleccionada?.Id;
            ViewBag.Editar = editar && seleccionada != null;
            return View(aeronaves);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Administrativos)]
        public async Task<IActionResult> EditarAeronave(string aeronaveId, string? matricula, int modeloAeronaveId, string? estadoAeronaveCodigo)
        {
            if (!ObjectId.TryParse(aeronaveId, out _)) return NotFound();
            var aeronave = await _context.Aeronaves.Find(a => a.Id == aeronaveId).FirstOrDefaultAsync();
            if (aeronave == null)
            {
                TempData["Error"] = "La aeronave solicitada no existe.";
                return RedirectToAction(nameof(Aeronaves));
            }

            matricula = (matricula ?? "").Trim().ToUpper();
            var modelo = (await _context.Aeronaves.Find(a => a.Modelo.IdSql == modeloAeronaveId).FirstOrDefaultAsync())?.Modelo;
            var estados = await _context.CatalogoAsync("EstadoAeronave");

            string? error = null;
            if (matricula.Length == 0 || matricula.Length > 15)
                error = "El identificador es obligatorio y admite hasta 15 caracteres.";
            else if (await _context.Aeronaves.Find(a => a.Matricula == matricula && a.Id != aeronaveId).AnyAsync())
                error = "Ya existe otra aeronave con el identificador " + matricula + ".";
            else if (modelo == null || modelo.CapacidadAsientos > Vuelo.CapacidadMaximaVIP)
                error = "Seleccione un modelo válido (capacidad máxima de siete asientos, RN-03).";
            else if (!estados.Any(e => e.Codigo == estadoAeronaveCodigo))
                error = "Seleccione un estado operativo válido.";

            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Aeronaves), new { id = aeronaveId, editar = true });
            }

            await _context.Aeronaves.UpdateOneAsync(a => a.Id == aeronaveId, Builders<Aeronave>.Update
                .Set(a => a.Matricula, matricula)
                .Set(a => a.Modelo, modelo)
                .Set(a => a.Estado, estadoAeronaveCodigo));

            // La copia embebida en los vuelos futuros se actualiza con la nueva matrícula
            await _context.Vuelos.UpdateManyAsync(v => v.Aeronave != null && v.Aeronave.AeronaveId == aeronaveId && v.FechaOperacion >= Fechas.Hoy,
                Builders<Vuelo>.Update.Set(v => v.Aeronave!.Matricula, matricula));

            long vuelosProximos = await _context.Vuelos.CountDocumentsAsync(v => v.Aeronave != null && v.Aeronave.AeronaveId == aeronaveId
                && v.FechaOperacion >= Fechas.Hoy && v.Estado != "CANCELADO" && v.Estado != "COMPLETADO");
            string aviso = estadoAeronaveCodigo == "NO_DISPONIBLE" && vuelosProximos > 0
                ? " Atención: tiene " + vuelosProximos + " vuelos próximos asignados; reasígnelos en la pantalla 18."
                : "";
            TempData["Exito"] = "Cambios guardados en la aeronave " + matricula + "." + aviso;
            return RedirectToAction(nameof(Aeronaves), new { id = aeronaveId });
        }

        // ===================== Pantalla 20: usuarios, pasajeros y reservas =====================

        [HttpGet]
        [Authorize(Roles = "Superusuario,Administrador,Counter")]
        public async Task<IActionResult> Gestion(string? tab, string? buscar, string? filtro, int pagina = 1,
                                                 string? verUsuario = null, string? editarUsuario = null,
                                                 string? editarPasajero = null, bool nuevoPasajero = false)
        {
            bool esAdmin = EsAdministrativo();

            // El counter no ve la pestaña de usuarios
            tab = tab == "pasajeros" || tab == "reservas" ? tab : (esAdmin ? "usuarios" : "reservas");
            if (tab == "usuarios" && !esAdmin) tab = "reservas";

            buscar = (buscar ?? "").Trim();
            filtro = filtro ?? "";
            const int tamanoPagina = 15;
            pagina = Math.Max(1, pagina);

            ViewBag.Tab = tab;
            ViewBag.Buscar = buscar;
            ViewBag.Filtro = filtro;
            ViewBag.EsAdmin = esAdmin;
            ViewBag.EsSuperUsuario = User.IsInRole("Superusuario");

            var usuarios = await _userManager.Users.OrderBy(u => u.UserName).ToListAsync();
            ViewBag.RolesDisponibles = await _roleManager.Roles.OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync();
            List<string> disponibles = ViewBag.RolesDisponibles;
            ViewBag.RolesAsignables = disponibles.Where(r => User.IsInRole("Superusuario") || r != "Superusuario").ToList();
            ViewBag.NombreUsuario = usuarios.ToDictionary(u => u.Id, u => u.UserName ?? "");

            if (tab == "usuarios")
            {
                // Rol principal de cada usuario
                var rolesUsuario = new Dictionary<string, string>();
                foreach (var u in usuarios)
                {
                    var roles = await _userManager.GetRolesAsync(u);
                    rolesUsuario[u.Id] = RolesUsuarios.Todos.FirstOrDefault(r => roles.Contains(r)) ?? roles.FirstOrDefault() ?? "Sin rol";
                }

                var lista = usuarios.AsEnumerable();
                if (buscar != "")
                {
                    string b = buscar.ToLower();
                    lista = lista.Where(u => (u.UserName ?? "").ToLower().Contains(b) || (u.Email ?? "").ToLower().Contains(b));
                }
                if (filtro != "") lista = lista.Where(u => rolesUsuario[u.Id] == filtro);

                var filtrados = lista.ToList();
                ViewBag.TotalPaginas = Math.Max(1, (int)Math.Ceiling(filtrados.Count / (double)tamanoPagina));
                ViewBag.Usuarios = filtrados.Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina).ToList();
                ViewBag.RolesUsuario = rolesUsuario;
                ViewBag.Elevados = usuarios.Where(u => rolesUsuario[u.Id] == "Superusuario" || rolesUsuario[u.Id] == "Administrador").Select(u => u.Id).ToList();
                ViewBag.Bloqueados = usuarios.Where(u => u.LockoutEnd.HasValue && u.LockoutEnd.Value > DateTimeOffset.UtcNow).Select(u => u.Id).ToList();
                ViewBag.UsuarioActivoId = usuarios.FirstOrDefault(u => u.Id == editarUsuario)?.Id ?? usuarios.FirstOrDefault(u => u.Id == verUsuario)?.Id;

                var usuarioVer = usuarios.FirstOrDefault(u => u.Id == verUsuario);
                if (usuarioVer != null)
                {
                    ViewBag.UsuarioVer = usuarioVer;
                    ViewBag.HistorialReservas = await _context.Reservas.Find(r => r.UsuarioId == usuarioVer.Id)
                        .SortByDescending(r => r.FechaCreacion).ToListAsync();
                }

                var usuarioEditar = usuarios.FirstOrDefault(u => u.Id == editarUsuario);
                if (usuarioEditar != null)
                {
                    ViewBag.UsuarioEditar = usuarioEditar;
                    ViewBag.RolActual = rolesUsuario[usuarioEditar.Id];
                    bool cuentaAdministrativa = rolesUsuario[usuarioEditar.Id] == "Superusuario" || rolesUsuario[usuarioEditar.Id] == "Administrador";
                    ViewBag.PuedeAsignar = User.IsInRole("Superusuario") || !cuentaAdministrativa;
                }
            }

            if (tab == "pasajeros")
            {
                var pasajeros = await _context.Pasajeros.Find(_ => true).SortBy(p => p.Apellidos).ThenBy(p => p.Nombres).ToListAsync();
                if (buscar != "")
                {
                    string b = buscar.ToLower();
                    pasajeros = pasajeros.Where(p => p.NumeroDocumento.ToLower().Contains(b) || p.NombreCompleto.ToLower().Contains(b)
                                                  || (p.Correo ?? "").ToLower().Contains(b)).ToList();
                }
                if (filtro == "CEDULA" || filtro == "PASAPORTE")
                    pasajeros = pasajeros.Where(p => p.TipoDocumento.Codigo == filtro).ToList();

                ViewBag.TotalPaginas = Math.Max(1, (int)Math.Ceiling(pasajeros.Count / (double)tamanoPagina));
                ViewBag.Pasajeros = pasajeros.Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina).ToList();

                // Número de asignaciones de cada pasajero (para saber si se puede eliminar)
                var asignaciones = await _context.Asignaciones.Find(_ => true).ToListAsync();
                ViewBag.AsignacionesPasajero = pasajeros.ToDictionary(p => p.Id!, p => asignaciones.Count(a => a.PasajeroId == p.Id));

                if (esAdmin && (nuevoPasajero || !string.IsNullOrEmpty(editarPasajero)))
                {
                    var pasajero = nuevoPasajero
                        ? new Pasajero()
                        : await _context.Pasajeros.Find(p => p.Id == editarPasajero).FirstOrDefaultAsync();
                    if (pasajero != null)
                    {
                        ViewBag.PasajeroForm = pasajero;
                        ViewBag.EsNuevoPasajero = pasajero.Id == null;
                        ViewBag.TiposDocumento = new SelectList(await _context.CatalogoAsync("TipoDocumentoIdentidad"), "Codigo", "Descripcion", pasajero.TipoDocumento.Codigo);
                    }
                }
            }

            if (tab == "reservas")
            {
                var reservas = await _context.Reservas.Find(_ => true).SortByDescending(r => r.FechaCreacion).ToListAsync();
                await _context.CargarDetalleAsync(reservas);

                if (buscar != "")
                {
                    string b = buscar.ToUpper();
                    var pasajerosConDocumento = await _context.Pasajeros.Find(p => p.NumeroDocumento.Contains(b)).ToListAsync();
                    var conDocumento = pasajerosConDocumento.Select(p => p.Id).ToList();
                    reservas = reservas.Where(r => r.Codigo.Contains(b) || r.Asignaciones.Any(a => conDocumento.Contains(a.PasajeroId))).ToList();
                }
                if (filtro != "") reservas = reservas.Where(r => r.EstadoEfectivo == filtro).ToList();

                ViewBag.TotalPaginas = Math.Max(1, (int)Math.Ceiling(reservas.Count / (double)tamanoPagina));
                ViewBag.Reservas = reservas.Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina).ToList();
            }

            ViewBag.Pagina = pagina;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Administrativos)]
        public async Task<IActionResult> EditarUsuario(string userId, string? email)
        {
            email = (email ?? "").Trim();
            if (!Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                TempData["Error"] = "Ingrese un correo electrónico válido.";
                return RedirectToAction(nameof(Gestion), new { tab = "usuarios", editarUsuario = userId });
            }

            var usuario = await _userManager.FindByIdAsync(userId);
            if (usuario == null)
            {
                TempData["Error"] = "El usuario no existe.";
                return RedirectToAction(nameof(Gestion), new { tab = "usuarios" });
            }

            bool cuentaElevada = await _userManager.IsInRoleAsync(usuario, RolesUsuarios.Superusuario)
                              || await _userManager.IsInRoleAsync(usuario, RolesUsuarios.Administrador);
            if (cuentaElevada && !User.IsInRole(RolesUsuarios.Superusuario))
            {
                TempData["Error"] = "Solo el Superusuario puede modificar cuentas administrativas.";
                return RedirectToAction(nameof(Gestion), new { tab = "usuarios" });
            }

            var resultado = await _userManager.SetEmailAsync(usuario, email);
            if (!resultado.Succeeded)
            {
                TempData["Error"] = "No se guardaron los cambios: " + string.Join(" ", resultado.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(Gestion), new { tab = "usuarios", editarUsuario = userId });
            }

            TempData["Exito"] = "Cambios guardados para " + usuario.UserName + ".";
            return RedirectToAction(nameof(Gestion), new { tab = "usuarios" });
        }

        // MOD-11: asignación del rol principal de un usuario.
        // El Administrador no puede dar el rol Superusuario ni cambiar cuentas Superusuario o Administrador.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Administrativos)]
        public async Task<IActionResult> AsignarRol(string userId, string? rol)
        {
            bool esSuperusuario = User.IsInRole(RolesUsuarios.Superusuario);
            if (string.IsNullOrEmpty(rol) || !await _roleManager.RoleExistsAsync(rol)
                || (!esSuperusuario && rol == RolesUsuarios.Superusuario))
            {
                TempData["Error"] = "Seleccione un rol válido.";
                return RedirectToAction(nameof(Gestion), new { tab = "usuarios", editarUsuario = userId });
            }
            if (userId == User.FindFirstValue(ClaimTypes.NameIdentifier) && rol != RolesUsuarios.Superusuario)
            {
                TempData["Error"] = "No puede quitarse su propio rol de Superusuario.";
                return RedirectToAction(nameof(Gestion), new { tab = "usuarios", editarUsuario = userId });
            }

            var usuario = await _userManager.FindByIdAsync(userId);
            if (usuario == null)
            {
                TempData["Error"] = "El usuario no existe.";
                return RedirectToAction(nameof(Gestion), new { tab = "usuarios" });
            }

            var actuales = await _userManager.GetRolesAsync(usuario);
            if (!esSuperusuario && (actuales.Contains(RolesUsuarios.Superusuario) || actuales.Contains(RolesUsuarios.Administrador)))
            {
                TempData["Error"] = "Solo el Superusuario puede cambiar el rol de cuentas administrativas.";
                return RedirectToAction(nameof(Gestion), new { tab = "usuarios" });
            }
            await _userManager.RemoveFromRolesAsync(usuario, actuales.Where(r => r != rol));
            if (!actuales.Contains(rol)) await _userManager.AddToRoleAsync(usuario, rol);

            // El cambio se aplica en la próxima petición del usuario
            await _userManager.UpdateSecurityStampAsync(usuario);

            TempData["Exito"] = "Rol de " + usuario.UserName + " actualizado a " + rol + ".";
            return RedirectToAction(nameof(Gestion), new { tab = "usuarios" });
        }

        // MOD-10: eliminación de cuentas (solo Superusuario).
        // Integridad: no se elimina la propia cuenta ni una cuenta con reservas (UsuarioId en MongoDB).
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesUsuarios.Superusuario)]
        public async Task<IActionResult> EliminarUsuario(string userId)
        {
            var usuario = await _userManager.FindByIdAsync(userId);
            string? error = null;
            if (usuario == null)
                error = "El usuario no existe.";
            else if (userId == User.FindFirstValue(ClaimTypes.NameIdentifier))
                error = "No puede eliminar su propia cuenta.";
            else if (await _context.Reservas.Find(r => r.UsuarioId == userId).AnyAsync())
                error = "No se puede eliminar: la cuenta tiene reservas registradas. Puede cambiarle el rol.";

            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Gestion), new { tab = "usuarios" });
            }

            var resultado = await _userManager.DeleteAsync(usuario!);
            if (!resultado.Succeeded)
            {
                TempData["Error"] = "No se eliminó la cuenta: " + string.Join(" ", resultado.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(Gestion), new { tab = "usuarios" });
            }

            TempData["Exito"] = "Cuenta " + usuario!.UserName + " eliminada.";
            return RedirectToAction(nameof(Gestion), new { tab = "usuarios" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Administrativos)]
        public async Task<IActionResult> GuardarPasajero(string? pasajeroId, string? tipoDocumentoCodigo, string? numeroDocumento, string? nombres,
                                                         string? apellidos, DateTime? fechaNacimiento, string? correo, string? telefono)
        {
            if (!string.IsNullOrEmpty(pasajeroId) && !ObjectId.TryParse(pasajeroId, out _)) return NotFound();
            var pasajero = string.IsNullOrEmpty(pasajeroId)
                ? new Pasajero { FechaRegistro = Fechas.Ahora }
                : await _context.Pasajeros.Find(p => p.Id == pasajeroId).FirstOrDefaultAsync();
            if (pasajero == null)
            {
                TempData["Error"] = "El pasajero no existe.";
                return RedirectToAction(nameof(Gestion), new { tab = "pasajeros" });
            }

            pasajero.TipoDocumento = new TipoDocumento
            {
                Codigo = tipoDocumentoCodigo ?? "",
                Descripcion = tipoDocumentoCodigo == "PASAPORTE" ? "Pasaporte" : "Cédula de identidad"
            };
            pasajero.NumeroDocumento = numeroDocumento ?? "";
            pasajero.Nombres = nombres ?? "";
            pasajero.Apellidos = apellidos ?? "";
            pasajero.FechaNacimiento = Fechas.ParaMongo(fechaNacimiento);
            pasajero.Correo = correo;
            pasajero.Telefono = telefono;

            string? error = pasajero.ValidarDatosCompletos(1)?.Replace("Pasajero 1: ", "");
            if (error == null && await _context.Pasajeros.Find(p => p.TipoDocumento.Codigo == pasajero.TipoDocumento.Codigo
                    && p.NumeroDocumento == pasajero.NumeroDocumento && p.Id != pasajero.Id).AnyAsync())
                error = "Ya existe un pasajero con ese documento.";

            if (error != null)
            {
                TempData["Error"] = char.ToUpper(error[0]) + error.Substring(1);
                return string.IsNullOrEmpty(pasajeroId)
                    ? RedirectToAction(nameof(Gestion), new { tab = "pasajeros", nuevoPasajero = true })
                    : RedirectToAction(nameof(Gestion), new { tab = "pasajeros", editarPasajero = pasajeroId });
            }

            if (pasajero.Id == null)
            {
                pasajero.IdSql = await _context.SiguienteIdAsync(_context.Pasajeros, x => x.IdSql);
                await _context.Pasajeros.InsertOneAsync(pasajero);
            }
            else
            {
                await _context.Pasajeros.ReplaceOneAsync(p => p.Id == pasajero.Id, pasajero);
            }

            TempData["Exito"] = "Cambios guardados.";
            return RedirectToAction(nameof(Gestion), new { tab = "pasajeros", buscar = pasajero.NumeroDocumento });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesUsuarios.Superusuario)]
        public async Task<IActionResult> EliminarPasajero(string pasajeroId)
        {
            if (!ObjectId.TryParse(pasajeroId, out _)) return NotFound();
            var pasajero = await _context.Pasajeros.Find(p => p.Id == pasajeroId).FirstOrDefaultAsync();
            if (pasajero == null)
                TempData["Error"] = "El pasajero no existe.";
            else if (await _context.Asignaciones.Find(a => a.PasajeroId == pasajeroId).AnyAsync())
                TempData["Error"] = "No se puede eliminar: el pasajero tiene reservas asociadas.";
            else
            {
                await _context.Pasajeros.DeleteOneAsync(p => p.Id == pasajeroId);
                TempData["Exito"] = "Pasajero " + pasajero.NombreCompleto + " eliminado.";
            }
            return RedirectToAction(nameof(Gestion), new { tab = "pasajeros" });
        }

        // ===================== Pantalla 21: consultas y reportes =====================

        [HttpGet]
        [Authorize(Roles = Administrativos)]
        public async Task<IActionResult> Reportes(string? consulta, DateTime? desde, DateTime? hasta, string? rutaId, string? aeronaveId, string? estado)
        {
            desde = Fechas.ParaMongo(desde);
            hasta = Fechas.ParaMongo(hasta);
            if (!ObjectId.TryParse(rutaId, out _)) rutaId = null;
            if (!ObjectId.TryParse(aeronaveId, out _)) aeronaveId = null;
            consulta = consulta == "reservas" || consulta == "pagos" ? consulta : "ocupacion";
            var fDesde = (desde ?? Fechas.Hoy.AddDays(-30)).Date;
            var fHasta = (hasta ?? Fechas.Hoy.AddDays(30)).Date;
            if (fHasta < fDesde)
            {
                ViewBag.ErrorFiltro = "La fecha «Hasta» no puede ser anterior a la fecha «Desde».";
                fHasta = fDesde.AddDays(30);
            }
            if ((fHasta - fDesde).TotalDays > 366)
            {
                ViewBag.ErrorFiltro = "El rango no puede superar 366 días.";
                fHasta = fDesde.AddDays(366);
            }

            // Filtro común por ruta y aeronave del vuelo
            bool CumpleVuelo(Vuelo v) => (string.IsNullOrEmpty(rutaId) || v.Ruta.RutaId == rutaId)
                                      && (string.IsNullOrEmpty(aeronaveId) || v.Aeronave?.AeronaveId == aeronaveId);

            if (consulta == "ocupacion")
            {
                var vuelos = (await _context.Vuelos.Find(v => v.FechaOperacion >= fDesde && v.FechaOperacion <= fHasta).ToListAsync())
                    .Where(CumpleVuelo)
                    .Where(v => string.IsNullOrEmpty(estado) || v.Estado == estado)
                    .OrderBy(v => v.Salida)
                    .ToList();
                await _context.CargarOcupacionesAsync(vuelos);
                ViewBag.Ocupacion = vuelos;
                ViewBag.TotalCapacidad = vuelos.Where(v => v.Aeronave != null).Sum(v => v.Capacidad);
                ViewBag.TotalReservados = vuelos.Sum(v => v.AsientosReservados);
                ViewBag.TotalConfirmados = vuelos.Sum(v => v.AsientosConfirmados);
                ViewBag.TotalDisponibles = vuelos.Where(v => v.Aeronave != null).Sum(v => v.AsientosDisponibles);
            }
            else
            {
                var reservas = await _context.Reservas.Find(_ => true).ToListAsync();
                await _context.CargarDetalleAsync(reservas);
                var filtradas = reservas.Where(r => string.IsNullOrEmpty(rutaId) && string.IsNullOrEmpty(aeronaveId) || r.Tramos.Any(CumpleVuelo)).ToList();

                if (consulta == "reservas")
                {
                    ViewBag.Reservas = filtradas
                        .Where(r => r.FechaCreacion >= fDesde && r.FechaCreacion < fHasta.AddDays(1))
                        .Where(r => string.IsNullOrEmpty(estado) || r.EstadoEfectivo == estado)
                        .OrderByDescending(r => r.FechaCreacion)
                        .ToList();

                    // Resumen por estado: { estado, reservas, pasajeros, importe }
                    List<Reserva> lista = ViewBag.Reservas;
                    ViewBag.ResumenEstados = lista.GroupBy(r => r.EstadoEfectivo).OrderBy(g => g.Key)
                        .Select(g => new[] { g.Key, g.Count().ToString(), g.Sum(r => r.NumPasajeros).ToString(), g.Sum(r => r.ImporteTotal).ToString("N2") })
                        .ToList();
                }
                else
                {
                    var porId = filtradas.ToDictionary(r => r.Id!);
                    var compras = await _context.Compras.Find(c => c.FechaCompra >= fDesde && c.FechaCompra < fHasta.AddDays(1)).ToListAsync();
                    foreach (var c in compras) c.Reserva = porId.GetValueOrDefault(c.ReservaId);
                    ViewBag.Pagos = compras
                        .Where(c => c.Reserva != null && (string.IsNullOrEmpty(estado) || c.Estado == estado))
                        .OrderByDescending(c => c.FechaCompra)
                        .ToList();
                    List<Compra> pagos = ViewBag.Pagos;
                    ViewBag.TotalImporte = pagos.Sum(c => c.Importe);
                    ViewBag.TotalAprobado = pagos.Sum(c => c.Aprobado);
                }
            }

            var aeronaves = await _context.Aeronaves.Find(_ => true).SortBy(a => a.Matricula).ToListAsync();
            ViewBag.RutasLista = await RutasListaAsync(rutaId);
            ViewBag.AeronavesLista = new SelectList(aeronaves, "Id", "Matricula", aeronaveId);
            ViewBag.Consulta = consulta;
            ViewBag.Desde = fDesde.ToString("yyyy-MM-dd");
            ViewBag.Hasta = fHasta.ToString("yyyy-MM-dd");
            ViewBag.RutaId = rutaId;
            ViewBag.AeronaveId = aeronaveId;
            ViewBag.Estado = estado ?? "";
            ViewBag.FechaCorte = DateTime.Now;
            return View();
        }
    }
}
