using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Utilitarios.Filters;
using MoldeMVC_Core.Utilitarios.Services;
using MoldeMVC_Core.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MoldeMVC_Core.Controllers
{
    [Authorize]
    public class ReservaController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ServicioPermisos _permisos;
        private readonly ILogger<ReservaController> _logger;

        public ReservaController(AerolineaMongoContext context, UserManager<IdentityUser> userManager, ServicioPermisos permisos, ILogger<ReservaController> logger)
        {
            _context = context;
            _userManager = userManager;
            _permisos = permisos;
            _logger = logger;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Reserva?estado=...
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index(string? estado)
        {
            try
            {
                var filtro = string.IsNullOrEmpty(estado) ? Builders<Reserva>.Filter.Empty : Builders<Reserva>.Filter.Eq(r => r.estado, estado);
                var reservas = await _context.Reservas
                    .Find(filtro)
                    .SortByDescending(r => r.fechaCreacion)
                    .ToListAsync();

                // Usuarios de Identity (SQL Server). En MongoDB solo se guarda su Id.
                var usuarios = (await EntityFrameworkQueryableExtensions.ToListAsync(_userManager.Users))
                    .ToDictionary(u => u.Id, u => u.UserName ?? u.Id);
                foreach (var r in reservas)
                {
                    r.UsuarioTexto = Reserva.NombreUsuario(usuarios, r.usuarioId);
                }

                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoReserva"), "codigo", "descripcion", estado);
                ViewData["PuedeCrear"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Reservas, AccionesPermiso.Crear);
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Reservas, AccionesPermiso.Actualizar);
                ViewData["PuedeEliminar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Reservas, AccionesPermiso.Eliminar);
                return View(reservas);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al listar las reservas.");
                TempData["Error"] = "No se pudieron consultar las reservas. Intente de nuevo.";
                return RedirectToAction("Index", "Home");
            }
        }

        // GET: Reserva/Details/5  (pasajeros, vuelos, asientos y compra)
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            try
            {
                var reserva = await _context.Reservas
                    .Find(AerolineaMongoContext.FiltroId<Reserva>(id))
                    .FirstOrDefaultAsync();
                if (reserva == null)
                {
                    return NotFound();
                }

                reserva.UsuarioTexto = Reserva.NombreUsuario(await _userManager.FindByIdAsync(reserva.usuarioId), reserva.usuarioId);
                reserva.Asignaciones = await _context.Asignaciones
                    .Find(a => a.reservaId == id)
                    .SortBy(a => a.idSql)
                    .ToListAsync();
                var pasajeros = await _context.Pasajeros
                    .Find(Builders<Pasajero>.Filter.In(p => p._id, reserva.Asignaciones.Select(a => a.pasajeroId)))
                    .ToListAsync();
                var vuelos = await _context.Vuelos
                    .Find(Builders<Vuelo>.Filter.In(v => v._id, reserva.Asignaciones.Select(a => a.vueloId)))
                    .ToListAsync();
                Asignacion.CalcularReferencias(reserva.Asignaciones, new[] { reserva }, pasajeros, vuelos);
                reserva.CompraDatos = await _context.Compras
                    .Find(c => c.reservaId == id)
                    .FirstOrDefaultAsync();

                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Reservas, AccionesPermiso.Actualizar);
                ViewData["PuedeAsignar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Asignaciones, AccionesPermiso.Crear);
                ViewData["PuedeComprar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Compras, AccionesPermiso.Crear);
                return View(reserva);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar la reserva.");
                TempData["Error"] = "No se pudo consultar la reserva. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= CREAR =======================

        // GET: Reserva/Create
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            try
            {
                var reserva = new Reserva { estado = "PENDIENTE", fechaExpiracion = DateTime.Now.AddHours(Reserva.HorasRetencion) };
                ViewData["Usuarios"] = new SelectList(await EntityFrameworkQueryableExtensions.ToListAsync(_userManager.Users.OrderBy(u => u.UserName)), "Id", "UserName", reserva.usuarioId);
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoReserva"), "codigo", "descripcion", reserva.estado);
                return View(reserva);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al preparar el formulario de reserva.");
                TempData["Error"] = "No se pudo abrir el formulario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Reserva/Create
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("usuarioId,fechaExpiracion,estado")] Reserva reserva)
        {
            try
            {
                // Una reserva nueva nace PENDIENTE; se confirma solo con un pago aprobado
                reserva.estado = "PENDIENTE";
                if (!string.IsNullOrEmpty(reserva.usuarioId) && await _userManager.FindByIdAsync(reserva.usuarioId) == null)
                {
                    ModelState.AddModelError("usuarioId", "Seleccione un usuario válido.");
                }
                if (reserva.fechaExpiracion == null || reserva.fechaExpiracion <= DateTime.Now)
                {
                    ModelState.AddModelError("fechaExpiracion", "Indique una fecha de expiración futura.");
                }
                if (ModelState.IsValid)
                {
                    try
                    {
                        reserva._id = ObjectId.GenerateNewId().ToString();
                        reserva.idSql = await _context.SiguienteIdSqlAsync(_context.Reservas);
                        reserva.codigoReserva = Reserva.Codigo(reserva.idSql);
                        reserva.fechaCreacion = AerolineaMongoContext.Ahora();
                        reserva.fechaExpiracion = DateTime.SpecifyKind(reserva.fechaExpiracion!.Value, DateTimeKind.Utc);
                        await _context.Reservas.InsertOneAsync(reserva);
                        return RedirectToAction(nameof(Details), new { id = reserva._id });
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                ViewData["Usuarios"] = new SelectList(await EntityFrameworkQueryableExtensions.ToListAsync(_userManager.Users.OrderBy(u => u.UserName)), "Id", "UserName", reserva.usuarioId);
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoReserva"), "codigo", "descripcion", reserva.estado);
                return View(reserva);
            }
            catch (MongoException ex)
            {
                // Falla al consultar la base: mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al registrar la reserva.");
                TempData["Error"] = "No se pudo registrar la reserva. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= EDITAR =======================

        // GET: Reserva/Edit/5  (cambio de estado y cancelacion)
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            try
            {
                var reserva = await _context.Reservas
                    .Find(AerolineaMongoContext.FiltroId<Reserva>(id))
                    .FirstOrDefaultAsync();
                if (reserva == null)
                {
                    return NotFound();
                }
                ViewData["Estados"] = new SelectList(Reserva.EstadosElegibles(await _context.ObtenerCatalogoAsync("EstadoReserva"), reserva.estado), "codigo", "descripcion", reserva.estado);
                ViewData["EstadoActual"] = reserva.estado;
                return View(reserva);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir la reserva para editar.");
                TempData["Error"] = "No se pudo abrir la reserva. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Reserva/Edit/5
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,usuarioId,fechaExpiracion,estado")] Reserva reserva)
        {
            try
            {
                var original = await _context.Reservas
                    .Find(AerolineaMongoContext.FiltroId<Reserva>(id))
                    .FirstOrDefaultAsync();
                if (id != reserva._id || original == null)
                {
                    return NotFound();
                }

                // Transiciones aprobadas (logica en Reserva_Calculos)
                if (!Reserva.EstadosPermitidos(original.estado).Contains(reserva.estado))
                {
                    ModelState.AddModelError("estado", "No se puede pasar de " + original.estado + " a " + reserva.estado + ".");
                }
                // CONFIRMADA solo con un pago aprobado registrado
                if (reserva.estado == "CONFIRMADA" && original.estado != "CONFIRMADA" &&
                    !await _context.Compras.Find(c => c.reservaId == id && c.pagos.Any(p => p.estado == "APROBADO")).AnyAsync())
                {
                    ModelState.AddModelError("estado", "La reserva solo se confirma con un pago aprobado. Registre la compra y el pago.");
                }
                if (ModelState.IsValid)
                {
                    try
                    {
                        // Lo que no se edita se toma de la base
                        original.fechaExpiracion = reserva.estado == "CONFIRMADA" ? null
                            : reserva.fechaExpiracion == null ? original.fechaExpiracion
                            : DateTime.SpecifyKind(reserva.fechaExpiracion.Value, DateTimeKind.Utc);
                        var estadoAnterior = original.estado;
                        original.estado = reserva.estado;
                        await _context.Reservas.ReplaceOneAsync(AerolineaMongoContext.FiltroId<Reserva>(id), original);

                        // 18.1: cancelar o expirar libera los asientos; confirmar los ocupa
                        var estadoAsignaciones = Reserva.EstadoAsignaciones(original.estado);
                        if (estadoAnterior != original.estado && estadoAsignaciones != null)
                        {
                            var estadosQueOcupan = await _context.EstadosQueOcupanAsync();
                            await _context.Asignaciones.UpdateManyAsync(
                                Builders<Asignacion>.Filter.Eq(a => a.reservaId, id) & Builders<Asignacion>.Filter.In(a => a.estado, estadosQueOcupan),
                                Builders<Asignacion>.Update.Set(a => a.estado, estadoAsignaciones));
                        }
                        return RedirectToAction(nameof(Details), new { id });
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                ViewData["Estados"] = new SelectList(Reserva.EstadosElegibles(await _context.ObtenerCatalogoAsync("EstadoReserva"), original.estado), "codigo", "descripcion", reserva.estado);
                ViewData["EstadoActual"] = original.estado;
                return View(reserva);
            }
            catch (MongoException ex)
            {
                // Falla al consultar la base: mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al actualizar la reserva.");
                TempData["Error"] = "No se pudo actualizar la reserva. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Reserva/Delete/5
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            try
            {
                var reserva = await _context.Reservas
                    .Find(AerolineaMongoContext.FiltroId<Reserva>(id))
                    .FirstOrDefaultAsync();
                if (reserva == null)
                {
                    return NotFound();
                }
                reserva.UsuarioTexto = Reserva.NombreUsuario(await _userManager.FindByIdAsync(reserva.usuarioId), reserva.usuarioId);
                return View(reserva);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir la reserva para eliminar.");
                TempData["Error"] = "No se pudo abrir la reserva. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Reserva/Delete/5
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            try
            {
                var reserva = await _context.Reservas
                    .Find(AerolineaMongoContext.FiltroId<Reserva>(id))
                    .FirstOrDefaultAsync();
                if (reserva == null)
                {
                    return NotFound();
                }
                if (await _context.Asignaciones.Find(a => a.reservaId == id).AnyAsync() || await _context.Compras.Find(c => c.reservaId == id).AnyAsync())
                {
                    reserva.UsuarioTexto = Reserva.NombreUsuario(await _userManager.FindByIdAsync(reserva.usuarioId), reserva.usuarioId);
                    ModelState.AddModelError("", "No se puede eliminar: la reserva tiene asientos o compra. Cámbiela a CANCELADA para liberar los asientos.");
                    return View("Delete", reserva);
                }
                await _context.Reservas.DeleteOneAsync(AerolineaMongoContext.FiltroId<Reserva>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException ex)
            {
                // Mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al eliminar la reserva.");
                TempData["Error"] = "No se pudo eliminar el registro. Intente de nuevo.";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }
    }
}
