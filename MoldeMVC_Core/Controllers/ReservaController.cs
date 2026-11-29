using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Utilitarios.Filters;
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

        public ReservaController(AerolineaMongoContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Reserva?estado=...  (pantalla 13)
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index(string? estado)
        {
            var filtro = string.IsNullOrEmpty(estado) ? Builders<Reserva>.Filter.Empty : Builders<Reserva>.Filter.Eq(r => r.estado, estado);
            var reservas = await _context.Reservas
                .Find(filtro)
                .SortByDescending(r => r.fechaCreacion)
                .ToListAsync();

            var usuarios = await UsuariosAsync();
            foreach (var r in reservas)
            {
                r.UsuarioTexto = NombreUsuario(usuarios, r.usuarioId);
            }

            ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoReserva"), "codigo", "descripcion", estado);
            return View(reservas);
        }

        // GET: Reserva/Details/5  (pasajeros, vuelos, asientos y compra)
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            var reserva = await _context.Reservas
                .Find(AerolineaMongoContext.FiltroId<Reserva>(id))
                .FirstOrDefaultAsync();
            if (reserva == null)
            {
                return NotFound();
            }

            reserva.UsuarioTexto = NombreUsuario(await UsuariosAsync(), reserva.usuarioId);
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

            return View(reserva);
        }

        // ======================= CREAR =======================

        // GET: Reserva/Create
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            // PENDIENTE (DP del grupo): tiempo de expiracion de una reserva pendiente. Por defecto 24 horas.
            var reserva = new Reserva { estado = "PENDIENTE", fechaExpiracion = DateTime.Now.AddHours(24) };
            await CargarListasAsync(reserva, null);
            return View(reserva);
        }

        // POST: Reserva/Create
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("usuarioId,fechaExpiracion,estado")] Reserva reserva)
        {
            // RT-04: una reserva nueva nace PENDIENTE; se confirma solo con un pago aprobado
            reserva.estado = "PENDIENTE";
            if (!string.IsNullOrEmpty(reserva.usuarioId) && await _userManager.FindByIdAsync(reserva.usuarioId) == null)
            {
                ModelState.AddModelError("usuarioId", "Seleccione un usuario válido.");
            }
            if (reserva.fechaExpiracion == null || reserva.fechaExpiracion <= DateTime.Now)
            {
                ModelState.AddModelError("fechaExpiracion", "Indique una fecha de expiración futura.");
            }
            if (!ModelState.IsValid)
            {
                await CargarListasAsync(reserva, null);
                return View(reserva);
            }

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
                await CargarListasAsync(reserva, null);
                return View(reserva);
            }
        }

        // ======================= EDITAR =======================

        // GET: Reserva/Edit/5  (pantalla 14: cambio de estado y cancelacion)
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            var reserva = await _context.Reservas
                .Find(AerolineaMongoContext.FiltroId<Reserva>(id))
                .FirstOrDefaultAsync();
            if (reserva == null)
            {
                return NotFound();
            }
            await CargarListasAsync(reserva, reserva.estado);
            return View(reserva);
        }

        // POST: Reserva/Edit/5
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,usuarioId,fechaExpiracion,estado")] Reserva reserva)
        {
            var original = await _context.Reservas
                .Find(AerolineaMongoContext.FiltroId<Reserva>(id))
                .FirstOrDefaultAsync();
            if (id != reserva._id || original == null)
            {
                return NotFound();
            }

            // RF-023: transiciones aprobadas (logica en Reserva_Calculos)
            if (!Reserva.EstadosPermitidos(original.estado).Contains(reserva.estado))
            {
                ModelState.AddModelError("estado", "No se puede pasar de " + original.estado + " a " + reserva.estado + ".");
            }
            // RT-04: CONFIRMADA solo con un pago aprobado registrado
            if (reserva.estado == "CONFIRMADA" && original.estado != "CONFIRMADA" &&
                !await _context.Compras.Find(c => c.reservaId == id && c.pagos.Any(p => p.estado == "APROBADO")).AnyAsync())
            {
                ModelState.AddModelError("estado", "La reserva solo se confirma con un pago aprobado (RT-04). Registre la compra y el pago.");
            }
            if (!ModelState.IsValid)
            {
                await CargarListasAsync(reserva, original.estado);
                return View(reserva);
            }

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
                    await _context.Asignaciones.UpdateManyAsync(Builders<Asignacion>.Filter.Eq(a => a.reservaId, id) & Builders<Asignacion>.Filter.In(a => a.estado, estadosQueOcupan), Builders<Asignacion>.Update.Set(a => a.estado, estadoAsignaciones));
                }
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                await CargarListasAsync(reserva, original.estado);
                return View(reserva);
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Reserva/Delete/5
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            var reserva = await _context.Reservas
                .Find(AerolineaMongoContext.FiltroId<Reserva>(id))
                .FirstOrDefaultAsync();
            if (reserva == null)
            {
                return NotFound();
            }
            reserva.UsuarioTexto = NombreUsuario(await UsuariosAsync(), reserva.usuarioId);
            return View(reserva);
        }

        // POST: Reserva/Delete/5
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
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
                reserva.UsuarioTexto = NombreUsuario(await UsuariosAsync(), reserva.usuarioId);
                ModelState.AddModelError("", "No se puede eliminar: la reserva tiene asientos o compra. Cámbiela a CANCELADA para liberar los asientos.");
                return View("Delete", reserva);
            }

            try
            {
                await _context.Reservas.DeleteOneAsync(AerolineaMongoContext.FiltroId<Reserva>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException)
            {
                // RT-08: mensaje sin detalles tecnicos
                ModelState.AddModelError("", "No se pudo eliminar el registro. Intente de nuevo.");
                return View("Delete", reserva);
            }
        }

        // ======================= METODOS DE APOYO =======================

        private async Task CargarListasAsync(Reserva reserva, string? estadoActual)
        {
            ViewData["Usuarios"] = new SelectList(await UsuariosAsync(), "Key", "Value", reserva.usuarioId);
            var estados = await _context.ObtenerCatalogoAsync("EstadoReserva");
            if (estadoActual != null)
            {
                estados = estados.Where(e => Reserva.EstadosPermitidos(estadoActual).Contains(e.codigo)).ToList();
            }
            ViewData["Estados"] = new SelectList(estados, "codigo", "descripcion", reserva.estado);
            ViewData["EstadoActual"] = estadoActual;
        }

        // Usuarios de Identity (SQL Server). RT-06: en MongoDB solo se guarda su Id.
        private async Task<Dictionary<string, string>> UsuariosAsync()
        {
            var usuarios = await EntityFrameworkQueryableExtensions.ToListAsync(_userManager.Users.OrderBy(u => u.UserName));
            return usuarios.ToDictionary(u => u.Id, u => u.UserName ?? u.Id);
        }

        private static string NombreUsuario(Dictionary<string, string> usuarios, string id)
        {
            return usuarios.TryGetValue(id, out var nombre) ? nombre : "(no registrado) " + id;
        }
    }
}
