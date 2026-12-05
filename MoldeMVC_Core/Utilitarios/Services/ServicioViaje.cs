using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MoldeMVC_Core.Utilitarios.Services
{
    //******************** Servicio del recorrido del cliente ********************
    // - Guarda en la SESION la seleccion temporal (asientos y pasajeros) hasta confirmar la reserva.
    // - Revalida en el servidor la disponibilidad antes de registrar.
    // - Registra reserva, pasajeros y asientos; si algo falla, deshace lo guardado.
    // - Registra el pago simulado y la cancelacion con las mismas reglas del CRUD.
    public class ServicioViaje
    {
        // Prefijo de las variables de sesion del recorrido (asientos y pasajeros elegidos)
        private const string Prefijo = "Viaje.";

        private readonly AerolineaMongoContext _context;
        private readonly IHttpContextAccessor _http;
        private readonly ILogger<ServicioViaje> _logger;

        public ServicioViaje(AerolineaMongoContext context, IHttpContextAccessor http, ILogger<ServicioViaje> logger)
        {
            _context = context;
            _http = http;
            _logger = logger;
        }

        private ISession Sesion => _http.HttpContext!.Session;

        // ======================= SELECCION TEMPORAL EN LA SESION =======================

        // La seleccion es una Reserva sin guardar: sus Asignaciones tienen vueloId y numeroAsiento,
        // y pasajeroId = "1", "2"... (el numero de pasajero hasta que se registren sus datos).
        // Se guarda en la sesion campo por campo con SetString / SetInt32 (como en la guia de Sesiones).
        public Reserva? LeerSeleccion()
        {
            var cantidad = Sesion.GetInt32(Prefijo + "Asientos");
            if (cantidad == null)
            {
                return null;
            }
            var seleccion = new Reserva();
            for (var i = 0; i < cantidad; i++)
            {
                seleccion.Asignaciones.Add(new Asignacion
                {
                    pasajeroId = Sesion.GetString(Prefijo + "Asiento" + i + ".pasajero") ?? "",
                    vueloId = Sesion.GetString(Prefijo + "Asiento" + i + ".vuelo") ?? "",
                    numeroAsiento = Sesion.GetInt32(Prefijo + "Asiento" + i + ".numero") ?? 0
                });
            }
            return seleccion;
        }

        public void GuardarSeleccion(Reserva seleccion)
        {
            QuitarVariables(Prefijo + "Asiento");
            Sesion.SetInt32(Prefijo + "Asientos", seleccion.Asignaciones.Count);
            for (var i = 0; i < seleccion.Asignaciones.Count; i++)
            {
                var a = seleccion.Asignaciones[i];
                Sesion.SetString(Prefijo + "Asiento" + i + ".pasajero", a.pasajeroId);
                Sesion.SetString(Prefijo + "Asiento" + i + ".vuelo", a.vueloId);
                Sesion.SetInt32(Prefijo + "Asiento" + i + ".numero", a.numeroAsiento);
            }
        }

        // Datos escritos de cada pasajero (paso 2), uno por uno
        public List<Pasajero> LeerPasajeros()
        {
            var pasajeros = new List<Pasajero>();
            var cantidad = Sesion.GetInt32(Prefijo + "Pasajeros") ?? 0;
            for (var i = 0; i < cantidad; i++)
            {
                var clave = Prefijo + "Pasajero" + i + ".";
                var nacimiento = Sesion.GetString(clave + "fechaNacimiento");
                pasajeros.Add(new Pasajero
                {
                    tipoDocumento = new TipoDocumento
                    {
                        codigo = Sesion.GetString(clave + "tipoDocumento") ?? "CEDULA",
                        descripcion = Sesion.GetString(clave + "tipoDocumentoTexto") ?? ""
                    },
                    numeroDocumento = Sesion.GetString(clave + "numeroDocumento") ?? "",
                    nombres = Sesion.GetString(clave + "nombres") ?? "",
                    apellidos = Sesion.GetString(clave + "apellidos") ?? "",
                    // La fecha se guarda como yyyy-MM-dd
                    fechaNacimiento = DateTime.TryParseExact(nacimiento, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var fecha)
                        ? DateTime.SpecifyKind(fecha, DateTimeKind.Utc) : null,
                    // Un dato opcional vacio vuelve como null
                    correo = string.IsNullOrEmpty(Sesion.GetString(clave + "correo")) ? null : Sesion.GetString(clave + "correo"),
                    telefono = string.IsNullOrEmpty(Sesion.GetString(clave + "telefono")) ? null : Sesion.GetString(clave + "telefono")
                });
            }
            return pasajeros;
        }

        public void GuardarPasajeros(List<Pasajero> pasajeros)
        {
            QuitarVariables(Prefijo + "Pasajero");
            Sesion.SetInt32(Prefijo + "Pasajeros", pasajeros.Count);
            for (var i = 0; i < pasajeros.Count; i++)
            {
                var p = pasajeros[i];
                var clave = Prefijo + "Pasajero" + i + ".";
                Sesion.SetString(clave + "tipoDocumento", p.tipoDocumento?.codigo ?? "CEDULA");
                Sesion.SetString(clave + "tipoDocumentoTexto", p.tipoDocumento?.descripcion ?? "");
                Sesion.SetString(clave + "numeroDocumento", p.numeroDocumento ?? "");
                Sesion.SetString(clave + "nombres", p.nombres ?? "");
                Sesion.SetString(clave + "apellidos", p.apellidos ?? "");
                Sesion.SetString(clave + "fechaNacimiento", p.fechaNacimiento?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "");
                Sesion.SetString(clave + "correo", p.correo ?? "");
                Sesion.SetString(clave + "telefono", p.telefono ?? "");
            }
        }

        public void LimpiarSeleccion()
        {
            QuitarVariables(Prefijo);
        }

        // Quita las variables de sesion que empiezan con el prefijo indicado
        private void QuitarVariables(string prefijo)
        {
            foreach (var clave in Sesion.Keys.Where(k => k.StartsWith(prefijo)).ToList())
            {
                Sesion.Remove(clave);
            }
        }

        // ======================= VUELOS Y ASIENTOS =======================

        // Las reservas pendientes vencidas pasan a EXPIRADA y liberan sus asientos
        public async Task ExpirarVencidasAsync()
        {
            var ahora = AerolineaMongoContext.Ahora();
            var vencidas = await _context.Reservas
                .Find(r => r.estado == "PENDIENTE" && r.fechaExpiracion != null && r.fechaExpiracion <= ahora)
                .ToListAsync();
            foreach (var r in vencidas)
            {
                await _context.Reservas.UpdateOneAsync(
                    Builders<Reserva>.Filter.Eq(x => x._id, r._id) & Builders<Reserva>.Filter.Eq(x => x.estado, "PENDIENTE"),
                    Builders<Reserva>.Update.Set(x => x.estado, "EXPIRADA"));
                await _context.Asignaciones.UpdateManyAsync(
                    Builders<Asignacion>.Filter.Eq(a => a.reservaId, r._id) & Builders<Asignacion>.Filter.Eq(a => a.estado, "PENDIENTE"),
                    Builders<Asignacion>.Update.Set(a => a.estado, Reserva.EstadoAsignaciones("EXPIRADA")));
                await _context.Compras.UpdateManyAsync(
                    Builders<Compra>.Filter.Eq(c => c.reservaId, r._id) & Builders<Compra>.Filter.Eq(c => c.estado, "PENDIENTE"),
                    Builders<Compra>.Update.Set(c => c.estado, "ANULADA"));
            }
        }

        // Vuelos en el orden pedido, con su plano de asientos y la ocupacion real
        public async Task<List<Vuelo>> CargarVuelosAsync(IEnumerable<string> ids)
        {
            await ExpirarVencidasAsync();
            var lista = ids.Where(id => ObjectId.TryParse(id, out _)).Distinct().ToList();
            var vuelos = await _context.Vuelos.Find(Builders<Vuelo>.Filter.In(v => v._id, lista)).ToListAsync();
            var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.In(a => a.vueloId, lista));
            var aeronaves = await _context.Aeronaves
                .Find(Builders<Aeronave>.Filter.In(a => a._id, vuelos.Where(v => v.aeronave != null).Select(v => v.aeronave!.aeronaveId)))
                .ToListAsync();
            foreach (var v in vuelos)
            {
                v.CalcularAsientos(aeronaves.FirstOrDefault(a => a._id == v.aeronave?.aeronaveId), asignaciones);
            }
            return lista.Select(id => vuelos.FirstOrDefault(v => v._id == id)).Where(v => v != null).Select(v => v!).ToList();
        }

        // Cada pasajero con un asiento libre y distinto en cada tramo
        public List<string> ValidarSeleccion(List<Vuelo> vuelos, Reserva seleccion, int pasajeros)
        {
            var errores = new List<string>();
            // La venta de un vuelo se cierra 2 horas antes de su salida
            var cierre = AerolineaMongoContext.Ahora().AddHours(Reserva.HorasCierreVenta);
            foreach (var (vuelo, t) in vuelos.Select((v, i) => (v, i + 1)))
            {
                if (!vuelo.Comercializable || vuelo.Salida < cierre)
                {
                    errores.Add("El vuelo " + vuelo.Codigo + " ya no está disponible para la venta.");
                    continue;
                }
                var delTramo = seleccion.Asignaciones.Where(a => a.vueloId == vuelo._id).ToList();
                for (var p = 1; p <= pasajeros; p++)
                {
                    var asignacion = delTramo.FirstOrDefault(a => a.pasajeroId == p.ToString());
                    if (asignacion == null)
                    {
                        errores.Add("Falta asignar asiento al Pasajero " + p + (vuelos.Count > 1 ? " en el tramo " + t : "") + ".");
                        continue;
                    }
                    var asiento = vuelo.Asientos.FirstOrDefault(a => a.Numero == asignacion.numeroAsiento);
                    if (asiento == null)
                    {
                        errores.Add("El asiento elegido para el Pasajero " + p + " no existe en la aeronave.");
                    }
                    else if (asiento.Ocupado)
                    {
                        errores.Add("El asiento " + asiento.Codigo + " acaba de ser ocupado. Seleccione otro.");
                    }
                }
                if (delTramo.GroupBy(a => a.numeroAsiento).Any(g => g.Count() > 1))
                {
                    errores.Add("Dos pasajeros no pueden tener el mismo asiento" + (vuelos.Count > 1 ? " en el tramo " + t : "") + ".");
                }
                if (delTramo.Count > (vuelo.AsientosDisponibles ?? 0))
                {
                    errores.Add("El vuelo " + vuelo.Codigo + " ya no tiene asientos para " + pasajeros + " pasajeros.");
                }
            }
            return errores.Distinct().ToList();
        }

        // ======================= REGISTRAR LA RESERVA =======================

        // Registra pasajeros (reutiliza el que ya existe con el mismo documento), la reserva PENDIENTE
        // y sus asientos PENDIENTE (morado). Si un paso falla, se deshace lo guardado.
        public async Task<(Reserva? Reserva, List<string> Errores)> RegistrarReservaAsync(string usuarioId, Reserva seleccion, List<Pasajero> pasajeros)
        {
            var vuelos = await CargarVuelosAsync(seleccion.Asignaciones.Select(a => a.vueloId));
            var errores = ValidarSeleccion(vuelos, seleccion, pasajeros.Count);
            if (errores.Count > 0)
            {
                return (null, errores);
            }

            var reservaId = ObjectId.GenerateNewId().ToString();
            var pasajerosNuevos = new List<string>();
            var asignacionesNuevas = new List<string>();
            try
            {
                // 1. Pasajeros: si ya existe ese documento, se reutiliza su registro
                var idsPasajeros = new List<string>();
                foreach (var p in pasajeros)
                {
                    var existente = await _context.Pasajeros
                        .Find(x => x.tipoDocumento.codigo == p.tipoDocumento.codigo && x.numeroDocumento == p.numeroDocumento)
                        .FirstOrDefaultAsync();
                    if (existente != null)
                    {
                        idsPasajeros.Add(existente._id);
                        continue;
                    }
                    p._id = ObjectId.GenerateNewId().ToString();
                    p.idSql = await _context.SiguienteIdSqlAsync(_context.Pasajeros);
                    p.fechaRegistro = AerolineaMongoContext.Ahora();
                    await _context.Pasajeros.InsertOneAsync(p);
                    pasajerosNuevos.Add(p._id);
                    idsPasajeros.Add(p._id);
                }

                // Un pasajero no puede tener dos asientos vigentes en el mismo vuelo
                var ocupan = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.In(a => a.vueloId, vuelos.Select(v => v._id)));
                foreach (var v in vuelos)
                {
                    for (var i = 0; i < idsPasajeros.Count; i++)
                    {
                        if (ocupan.Any(a => a.vueloId == v._id && a.pasajeroId == idsPasajeros[i]))
                        {
                            errores.Add("El Pasajero " + (i + 1) + " (" + pasajeros[i].numeroDocumento + ") ya tiene un asiento en el vuelo " + v.Codigo + ".");
                        }
                    }
                }
                if (errores.Count > 0)
                {
                    await DeshacerAsync(null, asignacionesNuevas, pasajerosNuevos);
                    return (null, errores);
                }

                // 2. Reserva PENDIENTE del usuario autenticado
                // Expira en 24 horas o 2 horas antes de la primera salida, lo que ocurra primero
                var ahora = AerolineaMongoContext.Ahora();
                var reserva = new Reserva
                {
                    _id = reservaId,
                    idSql = await _context.SiguienteIdSqlAsync(_context.Reservas),
                    usuarioId = usuarioId,
                    fechaCreacion = ahora,
                    fechaExpiracion = Reserva.Expiracion(ahora, vuelos.Min(v => v.Salida)),
                    estado = "PENDIENTE"
                };
                reserva.codigoReserva = Reserva.Codigo(reserva.idSql);
                await _context.Reservas.InsertOneAsync(reserva);

                // 3. Un asiento PENDIENTE (morado) por pasajero y por tramo
                foreach (var a in seleccion.Asignaciones)
                {
                    var vuelo = vuelos.First(v => v._id == a.vueloId);
                    var asignacion = new Asignacion
                    {
                        _id = ObjectId.GenerateNewId().ToString(),
                        idSql = await _context.SiguienteIdSqlAsync(_context.Asignaciones),
                        reservaId = reservaId,
                        pasajeroId = idsPasajeros[int.Parse(a.pasajeroId) - 1],
                        vueloId = a.vueloId,
                        numeroAsiento = a.numeroAsiento,
                        importeTramo = vuelo.Precio,
                        estado = "PENDIENTE",
                        fechaAsignacion = ahora,
                        checkIn = null
                    };
                    await _context.Asignaciones.InsertOneAsync(asignacion);
                    asignacionesNuevas.Add(asignacion._id);
                }

                // Revalidacion final: si otro cliente tomo un asiento mientras tanto, se deshace todo
                var ocupanAhora = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.In(a => a.vueloId, vuelos.Select(v => v._id)));
                var repetidos = ocupanAhora
                    .GroupBy(a => (a.vueloId, a.numeroAsiento))
                    .Where(g => g.Count() > 1 && g.Any(a => a.reservaId == reservaId))
                    .ToList();
                if (repetidos.Count > 0)
                {
                    await DeshacerAsync(reservaId, asignacionesNuevas, pasajerosNuevos);
                    var codigos = repetidos.Select(g => vuelos.First(v => v._id == g.Key.vueloId).Asientos.FirstOrDefault(s => s.Numero == g.Key.numeroAsiento)?.Codigo);
                    return (null, new List<string> { "El asiento " + string.Join(", ", codigos) + " ya no está disponible. Seleccione otro." });
                }

                return (reserva, errores);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al registrar la reserva del cliente.");
                await DeshacerAsync(reservaId, asignacionesNuevas, pasajerosNuevos);
                return (null, new List<string> { "No se pudo registrar la reserva. Intente de nuevo." });
            }
        }

        // MongoDB local no tiene transacciones (no es replica set): se borra lo que se alcanzo a guardar
        private async Task DeshacerAsync(string? reservaId, List<string> asignaciones, List<string> pasajeros)
        {
            try
            {
                if (asignaciones.Count > 0)
                    await _context.Asignaciones.DeleteManyAsync(Builders<Asignacion>.Filter.In(a => a._id, asignaciones));
                if (reservaId != null)
                    await _context.Reservas.DeleteOneAsync(AerolineaMongoContext.FiltroId<Reserva>(reservaId));
                if (pasajeros.Count > 0)
                    await _context.Pasajeros.DeleteManyAsync(Builders<Pasajero>.Filter.In(p => p._id, pasajeros));
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "No se pudo deshacer la reserva incompleta {Reserva}.", reservaId);
            }
        }

        // ======================= CONSULTAS DEL TITULAR =======================

        // Solo la reserva del usuario autenticado (nunca la de otro cliente)
        public async Task<Reserva?> ReservaDelUsuarioAsync(string? id, string usuarioId)
        {
            await ExpirarVencidasAsync();
            var reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(id)).FirstOrDefaultAsync();
            if (reserva == null || reserva.usuarioId != usuarioId)
            {
                return null;
            }
            await CompletarAsync(new List<Reserva> { reserva });
            return reserva;
        }

        // Pone en cada reserva sus asientos (con pasajero y vuelo) y su compra
        public async Task CompletarAsync(List<Reserva> reservas)
        {
            var ids = reservas.Select(r => r._id).ToList();
            var asignaciones = await _context.Asignaciones.Find(Builders<Asignacion>.Filter.In(a => a.reservaId, ids)).ToListAsync();
            var pasajeros = await _context.Pasajeros.Find(Builders<Pasajero>.Filter.In(p => p._id, asignaciones.Select(a => a.pasajeroId).Distinct())).ToListAsync();
            var vuelos = await _context.Vuelos.Find(Builders<Vuelo>.Filter.In(v => v._id, asignaciones.Select(a => a.vueloId).Distinct())).ToListAsync();
            var aeronaves = await _context.Aeronaves.Find(Builders<Aeronave>.Filter.In(a => a._id, vuelos.Where(v => v.aeronave != null).Select(v => v.aeronave!.aeronaveId).Distinct())).ToListAsync();
            var compras = await _context.Compras.Find(Builders<Compra>.Filter.In(c => c.reservaId, ids)).ToListAsync();
            Asignacion.CalcularReferencias(asignaciones, reservas, pasajeros, vuelos);
            foreach (var v in vuelos)
            {
                // Codigo del asiento (1D, 2I...) para mostrar
                v.CalcularAsientos(aeronaves.FirstOrDefault(a => a._id == v.aeronave?.aeronaveId), new List<Asignacion>());
            }
            foreach (var r in reservas)
            {
                r.Asignaciones = asignaciones.Where(a => a.reservaId == r._id)
                    .OrderBy(a => a.Vuelo?.fechaOperacion).ThenBy(a => a.Vuelo?.frecuencia.horaSalida).ThenBy(a => a.idSql).ToList();
                r.CompraDatos = compras.FirstOrDefault(c => c.reservaId == r._id);
            }
        }

        // ======================= COMPRA Y PAGO SIMULADO =======================

        // La compra de la reserva; si no existe, se crea PENDIENTE con el importe calculado en el servidor
        public async Task<Compra> ObtenerOCrearCompraAsync(Reserva reserva)
        {
            var compra = await _context.Compras.Find(c => c.reservaId == reserva._id).FirstOrDefaultAsync();
            if (compra != null)
            {
                return compra;
            }
            compra = new Compra
            {
                _id = ObjectId.GenerateNewId().ToString(),
                idSql = await _context.SiguienteIdSqlAsync(_context.Compras),
                reservaId = reserva._id,
                fechaCompra = AerolineaMongoContext.Ahora(),
                // Importe calculado en el servidor: suma de los asientos vigentes de la reserva
                importe = reserva.Asignaciones.Where(a => a.estado == "PENDIENTE" || a.estado == "CONFIRMADA").Sum(a => a.importeTramo),
                moneda = (await _context.ObtenerCatalogoAsync("Moneda")).FirstOrDefault()?.codigo ?? "USD",
                estado = "PENDIENTE",
                // Clave unica de la operacion
                claveIdempotencia = Guid.NewGuid().ToString()
            };
            await _context.Compras.InsertOneAsync(compra);
            return compra;
        }

        // Registra el pago simulado (solo marca, ultimos 4 digitos, titular y codigo SIM-...).
        // Aprobado: compra PAGADA, reserva y asientos CONFIRMADA y sus comprobantes.
        public async Task<string> RegistrarPagoAsync(Compra compra, Reserva reserva, PagoCompra pago, string numeroTarjeta)
        {
            var numero = numeroTarjeta.Replace(" ", "");
            pago.idSql = await _context.SiguienteIdSqlAsync(_context.Compras, "pagos");
            pago.fechaPago = AerolineaMongoContext.Ahora();
            pago.importe = compra.importe;
            pago.estado = Compra.ResultadoSimulado(numero);
            pago.ultimosCuatroDigitos = numero.Substring(numero.Length - 4);
            pago.nombreTitular = pago.nombreTitular?.Trim().ToUpper();
            pago.codigoOperacion = "SIM-" + reserva.codigoReserva + "-" + (compra.pagos.Count + 1).ToString("D2");
            pago.esSimulado = true;
            pago.mensajeResultado = pago.estado == "APROBADO" ? "Pago simulado aprobado." : "Pago simulado rechazado.";

            // Solo si la compra sigue PENDIENTE y sin pago aprobado (un doble clic no cobra dos veces)
            var filtro = Builders<Compra>.Filter.Eq(c => c._id, compra._id)
                & Builders<Compra>.Filter.Eq(c => c.estado, "PENDIENTE")
                & Builders<Compra>.Filter.Not(Builders<Compra>.Filter.ElemMatch(c => c.pagos, p => p.estado == "APROBADO"));
            var cambios = Builders<Compra>.Update.Push(c => c.pagos, pago);
            if (pago.estado == "APROBADO")
            {
                // Se emiten la confirmacion (CNF-) y el comprobante de venta academico (ACAD-)
                var todas = await _context.Compras.Find(Builders<Compra>.Filter.Empty).ToListAsync();
                var idComprobante = await _context.SiguienteIdSqlAsync(_context.Compras, "comprobantes");
                var comprobantes = new[] { "CONFIRMACION", "FACTURA" }.Select((tipo, i) => new ComprobanteCompra
                {
                    idSql = idComprobante + i,
                    tipo = tipo,
                    numero = Compra.SiguienteNumero(todas, tipo),
                    fechaEmision = AerolineaMongoContext.Ahora(),
                    estado = "EMITIDO"
                });
                cambios = cambios.Set(c => c.estado, "PAGADA").PushEach(c => c.comprobantes, comprobantes);
            }
            if ((await _context.Compras.UpdateOneAsync(filtro, cambios)).ModifiedCount == 0)
            {
                return "YA_PAGADA";
            }

            if (pago.estado == "APROBADO")
            {
                await _context.Reservas.UpdateOneAsync(
                    Builders<Reserva>.Filter.Eq(r => r._id, reserva._id) & Builders<Reserva>.Filter.Eq(r => r.estado, "PENDIENTE"),
                    Builders<Reserva>.Update.Set(r => r.estado, "CONFIRMADA").Set(r => r.fechaExpiracion, null));
                await _context.Asignaciones.UpdateManyAsync(
                    Builders<Asignacion>.Filter.Eq(a => a.reservaId, reserva._id) & Builders<Asignacion>.Filter.Eq(a => a.estado, "PENDIENTE"),
                    Builders<Asignacion>.Update.Set(a => a.estado, "CONFIRMADA"));
            }
            return pago.estado;
        }

        // ======================= CANCELAR =======================

        // Reserva CANCELADA y sus asientos CANCELADA (vuelven a verde). Una compra pendiente se anula.
        // Una compra pagada se anula con reverso simulado del pago (REVERSADO, con el motivo), la
        // confirmacion pasa a ANULADO y se emite una nota de credito academica.
        public async Task<bool> CancelarAsync(Reserva reserva, string? motivo)
        {
            var resultado = await _context.Reservas.UpdateOneAsync(
                Builders<Reserva>.Filter.Eq(r => r._id, reserva._id) & Builders<Reserva>.Filter.In(r => r.estado, new[] { "PENDIENTE", "CONFIRMADA" }),
                Builders<Reserva>.Update.Set(r => r.estado, "CANCELADA").Set(r => r.fechaExpiracion, null));
            if (resultado.ModifiedCount == 0)
            {
                return false; // el estado cambio mientras se revisaba
            }
            var estadosQueOcupan = await _context.EstadosQueOcupanAsync();
            await _context.Asignaciones.UpdateManyAsync(
                Builders<Asignacion>.Filter.Eq(a => a.reservaId, reserva._id) & Builders<Asignacion>.Filter.In(a => a.estado, estadosQueOcupan),
                Builders<Asignacion>.Update.Set(a => a.estado, Reserva.EstadoAsignaciones("CANCELADA")));
            await _context.Compras.UpdateManyAsync(
                Builders<Compra>.Filter.Eq(c => c.reservaId, reserva._id) & Builders<Compra>.Filter.Eq(c => c.estado, "PENDIENTE"),
                Builders<Compra>.Update.Set(c => c.estado, "ANULADA"));

            var compra = await _context.Compras.Find(c => c.reservaId == reserva._id && c.estado == "PAGADA").FirstOrDefaultAsync();
            if (compra != null)
            {
                foreach (var pago in compra.pagos.Where(p => p.estado == "APROBADO"))
                {
                    pago.estado = "REVERSADO";
                    pago.mensajeResultado = "Reverso simulado por cancelación: " + motivo?.Trim();
                }
                foreach (var c in compra.comprobantes.Where(c => c.tipo == "CONFIRMACION" && c.estado == "EMITIDO"))
                {
                    c.estado = "ANULADO";
                }
                compra.comprobantes.Add(new ComprobanteCompra
                {
                    idSql = await _context.SiguienteIdSqlAsync(_context.Compras, "comprobantes"),
                    tipo = "NOTA_CREDITO",
                    numero = Compra.SiguienteNumero(await _context.Compras.Find(Builders<Compra>.Filter.Empty).ToListAsync(), "NOTA_CREDITO"),
                    fechaEmision = AerolineaMongoContext.Ahora(),
                    estado = "EMITIDO"
                });
                await _context.Compras.UpdateOneAsync(
                    Builders<Compra>.Filter.Eq(c => c._id, compra._id) & Builders<Compra>.Filter.Eq(c => c.estado, "PAGADA"),
                    Builders<Compra>.Update.Set(c => c.estado, "ANULADA").Set(c => c.pagos, compra.pagos).Set(c => c.comprobantes, compra.comprobantes));
            }
            return true;
        }

        // ======================= CHECK-IN =======================

        // Busca la reserva por codigo y documento de uno de sus pasajeros (mensaje neutral si no coincide).
        // El titular ve solo las suyas; el counter (Asignaciones.Actualizar) puede atender cualquiera.
        public async Task<Reserva?> ReservaParaCheckInAsync(string codigoReserva, string documento, string usuarioId, bool esCounter)
        {
            var reserva = await _context.Reservas.Find(r => r.codigoReserva == codigoReserva.Trim().ToUpper()).FirstOrDefaultAsync();
            if (reserva == null || (!esCounter && reserva.usuarioId != usuarioId))
            {
                return null;
            }
            await CompletarAsync(new List<Reserva> { reserva });
            var tieneDocumento = reserva.Asignaciones.Any(a => a.Pasajero != null &&
                string.Equals(a.Pasajero.numeroDocumento, documento.Trim(), StringComparison.OrdinalIgnoreCase));
            return tieneDocumento ? reserva : null;
        }

        // Registra el check-in COMPLETADO de los asientos elegidos que sigan siendo elegibles.
        // El filtro de la actualizacion repite la regla (UX_CheckIn_Vigente): un solo check-in vigente.
        public async Task<(List<Asignacion> registrados, List<string> errores)> RegistrarCheckInAsync(Reserva reserva, IEnumerable<string> asignacionesIds)
        {
            var registrados = new List<Asignacion>();
            var errores = new List<string>();
            var ahora = AerolineaMongoContext.Ahora();
            foreach (var id in asignacionesIds.Distinct())
            {
                var asignacion = reserva.Asignaciones.FirstOrDefault(a => a._id == id);
                if (asignacion == null)
                {
                    continue; // no es de esta reserva
                }
                var motivo = asignacion.MotivoNoCheckIn(reserva, asignacion.Vuelo, ahora);
                if (motivo != null)
                {
                    errores.Add(asignacion.PasajeroTexto + " en " + asignacion.Vuelo?.Codigo + ": " + motivo);
                    continue;
                }
                var checkIn = new CheckInAsignacion
                {
                    idSql = await _context.SiguienteIdSqlAsync(_context.Asignaciones, null, "checkIn.idSql"),
                    fechaRegistro = ahora,
                    estado = "COMPLETADO"
                };
                var filtro = Builders<Asignacion>.Filter.Eq(a => a._id, id)
                    & Builders<Asignacion>.Filter.Eq(a => a.estado, "CONFIRMADA")
                    & Builders<Asignacion>.Filter.Ne("checkIn.estado", "COMPLETADO");
                var resultado = await _context.Asignaciones.UpdateOneAsync(filtro, Builders<Asignacion>.Update.Set(a => a.checkIn, checkIn));
                if (resultado.ModifiedCount == 1)
                {
                    asignacion.checkIn = checkIn;
                    registrados.Add(asignacion);
                }
                else
                {
                    errores.Add(asignacion.PasajeroTexto + " en " + asignacion.Vuelo?.Codigo + ": el check-in ya estaba registrado.");
                }
            }
            return (registrados, errores);
        }

        // ======================= COMPROBANTES =======================

        // Compras con comprobantes: las del usuario o, con Compras.Ver, las de todos
        public async Task<List<Reserva>> ReservasConComprobantesAsync(string usuarioId, bool verTodas)
        {
            var compras = await _context.Compras.Find(c => c.comprobantes.Any()).ToListAsync();
            var filtro = Builders<Reserva>.Filter.In(r => r._id, compras.Select(c => c.reservaId));
            if (!verTodas)
            {
                filtro &= Builders<Reserva>.Filter.Eq(r => r.usuarioId, usuarioId);
            }
            var reservas = await _context.Reservas.Find(filtro).ToListAsync();
            await CompletarAsync(reservas);
            return reservas;
        }
    }
    //***********************************************************************************************
}
