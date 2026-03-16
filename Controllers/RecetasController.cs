using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProyectoRecetas.Data;
using ProyectoRecetas.Models;
namespace ProyectoRecetas.Controllers
{
    [Authorize]
    public class RecetasController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _webHostEnvironment; // Para rutas de archivos
        public RecetasController(ApplicationDbContext context, IWebHostEnvironment webHostEnvironment)
        {
            _context = context;
            _webHostEnvironment = webHostEnvironment;
        }

        //Get: Recetas
        public async Task<IActionResult> Index(string buscarIngrediente, string buscarTitulo, ProyectoRecetas.Models.Dificultad? filtrarDificultad)
        {
            GestionarSesionYCookies(buscarIngrediente);

            var query = ObtenerQueryBase();

            query = AplicarFiltros(query, buscarIngrediente, buscarTitulo, filtrarDificultad);

            ViewBag.BuscarIngrediente = buscarIngrediente;
            ViewBag.BuscarTitulo = buscarTitulo;
            ViewBag.FiltroDificultad = filtrarDificultad;

            return View(await query.ToListAsync());
        }

        // ─── Métodos privados de apoyo ───────────────────────────────────────────────

        private void GestionarSesionYCookies(string buscarIngrediente)
        {
            HttpContext.Session.SetString("UltimoAcceso", DateTime.Now.ToString("dd/MM/yyyy HH:mm"));

            if (!string.IsNullOrEmpty(buscarIngrediente))
            {
                Response.Cookies.Append("UltimaBusqueda", buscarIngrediente, new CookieOptions
                {
                    Expires = DateTimeOffset.Now.AddDays(7)
                });
            }
            ViewBag.UltimaBusqueda = Request.Cookies["UltimaBusqueda"];
        }

        private IQueryable<Receta> ObtenerQueryBase()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var esAdmin = User.IsInRole("Admin");

            var query = _context.Recetas
                .Include(r => r.User)
                .Include(r => r.Ingredientes)
                .AsQueryable();

            if (!esAdmin)
            {
                query = query.Where(r => r.UserId == userId || r.EsPublica == true);
            }

            return query;
        }

        private IQueryable<Receta> AplicarFiltros(IQueryable<Receta> query, string buscarIngrediente, string buscarTitulo, ProyectoRecetas.Models.Dificultad? filtrarDificultad)
        {
            if (!string.IsNullOrEmpty(buscarIngrediente))
                query = query.Where(r => r.Ingredientes.Any(i => i.Nombre.Contains(buscarIngrediente)));

            if (!string.IsNullOrEmpty(buscarTitulo))
                query = query.Where(r => r.Titulo.Contains(buscarTitulo));

            if (filtrarDificultad.HasValue)
                query = query.Where(r => r.Dificultad == filtrarDificultad.Value);

            return query;
        }
        // GET: Recetas/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var receta = await _context.Recetas
                .Include(r => r.User)
                .Include(r => r.Ingredientes) 
                .FirstOrDefaultAsync(m => m.Id == id);

            if (receta == null) return NotFound();

            return View(receta);
        }

        // GET: Recetas/Create
        public IActionResult Create()
        {
            ViewData["UserId"] = new SelectList(_context.Users, "Id", "Id");
            return View();
        }

        // POST: Recetas/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,Titulo,Descripcion,TiempoCoccion,Dificultad,EsPublica")] Receta receta, IFormFile? foto, List<string> nombresIngredientes, List<string> cantidadesIngredientes)
        {
            receta.UserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            receta.FechaCreacion = DateTime.Now;

            if (ModelState.IsValid)
            {
                if (foto != null && foto.Length > 0)
                {
                    string nombreArchivo = Guid.NewGuid().ToString() + Path.GetExtension(foto.FileName);
                    string rutaArchivo = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads");
                    if (!Directory.Exists(rutaArchivo)) Directory.CreateDirectory(rutaArchivo);
                    string rutaCompleta = Path.Combine(rutaArchivo, nombreArchivo);
                    using (var stream = new FileStream(rutaCompleta, FileMode.Create))
                    {
                        await foto.CopyToAsync(stream);
                    }
                    receta.ImagenUrl = "/uploads/" + nombreArchivo;
                }
                // Añadir los ingredientes a la receta antes de guardar
                receta.Ingredientes = new List<Ingrediente>();
                for (int i = 0; i < nombresIngredientes.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(nombresIngredientes[i]))
                    {
                        receta.Ingredientes.Add(new Ingrediente
                        {
                            Nombre = nombresIngredientes[i],
                            Cantidad = cantidadesIngredientes.ElementAtOrDefault(i) ?? ""
                        });
                    }
                }

                _context.Add(receta);
                await _context.SaveChangesAsync(); 
                return RedirectToAction(nameof(Details), new { id = receta.Id }); 
            }
            return View(receta);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AgregarIngrediente(int recetaId, string nombre, string cantidad)
        {
            var ingrediente = new Ingrediente
            {
                Nombre = nombre,
                Cantidad = cantidad,
                RecetaId = recetaId
            };

            _context.Ingredientes.Add(ingrediente);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Details), new { id = recetaId });
        }

        // GET: Recetas/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {

            if (id == null)
            {
                return NotFound();
            }
            var receta = await _context.Recetas.FindAsync(id);
            if (receta == null) return NotFound();
            //VALIDACIÓN DE PERMISOS 
            var esAdmin = User.IsInRole("Admin");
            var esDueno = receta.UserId == User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!esAdmin && !esDueno)
            {
                return Forbid(); // Devuelve un error 403 Forbidden si el usuario no tiene permisos para editar la receta
            }
            ViewData["UserId"] = new SelectList(_context.Users, "Id", "Id", receta.UserId);
            return View(receta);
        }

        // POST: Recetas/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Titulo,Descripcion,TiempoCoccion,Dificultad,ImagenUrl,FechaCreacion,UserId,EsPublica")] Receta receta, IFormFile? foto)
        {
            if (id != receta.Id) return NotFound();

            // 1. Primero cargamos la receta original de la BD
            var recetaOriginal = await _context.Recetas
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == id);
            if (recetaOriginal == null) return NotFound();

            // 2. Comprobamos permisos usando recetaOriginal (no receta del formulario)
            var esAdmin = User.IsInRole("Admin");
            var esDueno = recetaOriginal.UserId == User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!esAdmin && !esDueno) return Forbid();

            // 3. Preservamos el UserId original
            receta.UserId = recetaOriginal.UserId;

            if (ModelState.IsValid)
            {
                try
                {
                    if (foto != null && foto.Length > 0)
                    {
                        string nombreArchivo = Guid.NewGuid().ToString() + Path.GetExtension(foto.FileName);
                        string rutaArchivo = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads");
                        if (!Directory.Exists(rutaArchivo)) Directory.CreateDirectory(rutaArchivo);
                        string rutaCompleta = Path.Combine(rutaArchivo, nombreArchivo);
                        using (var stream = new FileStream(rutaCompleta, FileMode.Create))
                        {
                            await foto.CopyToAsync(stream);
                        }
                        receta.ImagenUrl = "/uploads/" + nombreArchivo;
                    }

                    _context.Update(receta);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!RecetaExists(receta.Id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }

            return View(receta);
        }

        // GET: Recetas/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var receta = await _context.Recetas
                .Include(r => r.User)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (receta == null)
            {
                return NotFound();
            }

            return View(receta);
        }

        // POST: Recetas/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var receta = await _context.Recetas.FindAsync(id);
            if (receta != null)
            {
                _context.Recetas.Remove(receta);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool RecetaExists(int id)
        {
            return _context.Recetas.Any(e => e.Id == id);
        }
        // Vista: solo MIS recetas
        public async Task<IActionResult> MisRecetas()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var recetas = await _context.Recetas
                .Include(r => r.Ingredientes)
                .Where(r => r.UserId == userId)
                .ToListAsync();
            return View(recetas);
        }

        // Vista: recetas públicas de OTROS usuarios
        public async Task<IActionResult> RecetasComunidad()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var recetas = await _context.Recetas
                .Include(r => r.User)
                .Include(r => r.Ingredientes)
                .Where(r => r.EsPublica == true && r.UserId != userId)
                .ToListAsync();
            return View(recetas);
        }
    }
}
