using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;

namespace MoldeMVC_Core.Controllers
{
    public class HomeController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public HomeController(AerolineaMongoContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var aeropuertos = await _context.Aeropuertos.Find(a => a.Activo).SortBy(a => a.Localidad).ToListAsync();
            var lista = aeropuertos.Select(a => new { a.Id, Texto = a.Localidad + " (" + a.CodigoIATA + ")" });
            var quito = aeropuertos.FirstOrDefault(a => a.CodigoIATA == "UIO");

            ViewBag.Origenes = new SelectList(lista, "Id", "Texto", quito?.Id);
            ViewBag.Destinos = new SelectList(lista, "Id", "Texto");
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            ViewBag.RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
            return View();
        }
    }
}
