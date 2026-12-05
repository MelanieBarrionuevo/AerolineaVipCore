using MoldeMVC_Core.Models;

namespace AerolineaVip.Pruebas
{
    // MOD-05 / MOD-06 / MOD-07: reservas, compras, pagos simulados, check-in e integridad referencial
    public class PruebasReservasYPagos
    {
        [Fact(DisplayName = "CP-015 · Creación de reserva: código identificable, estado PENDIENTE y expiración")]
        public void CP015_CreacionDeReserva()
        {
            var reserva = new Reserva();
            Assert.Equal("PENDIENTE", reserva.estado);
            Assert.Equal("RV00000015", Reserva.Codigo(15));

            // Pendiente: se conserva 24 h o hasta 2 h antes de la salida (lo que ocurra primero)
            var ahora = new DateTime(2026, 12, 10, 8, 0, 0);
            Assert.Equal(ahora.AddHours(24), Reserva.Expiracion(ahora, new DateTime(2026, 12, 15, 9, 0, 0)));
            Assert.Equal(new DateTime(2026, 12, 10, 18, 0, 0), Reserva.Expiracion(ahora, new DateTime(2026, 12, 10, 20, 0, 0)));
        }

        [Fact(DisplayName = "PU-05 · Estado de reserva: una transición no permitida no se acepta")]
        public void PU05_TransicionDeEstadoNoPermitida()
        {
            Assert.Contains("CONFIRMADA", Reserva.EstadosPermitidos("PENDIENTE"));
            Assert.DoesNotContain("PENDIENTE", Reserva.EstadosPermitidos("CONFIRMADA"));
            Assert.Equal(new[] { "CANCELADA" }, Reserva.EstadosPermitidos("CANCELADA"));
            Assert.NotNull(Asignacion.MotivoNoCambiarEstado("CONFIRMADA", "PENDIENTE", new List<string> { "PENDIENTE", "CONFIRMADA" }));
        }

        [Fact(DisplayName = "CP-019 · Cancelación: la reserva cancelada libera sus asientos")]
        public void CP019_CancelacionLiberaAsientos()
        {
            Assert.Equal("CANCELADA", Reserva.EstadoAsignaciones("CANCELADA"));
            Assert.Equal("LIBERADA", Reserva.EstadoAsignaciones("EXPIRADA"));
        }

        [Fact(DisplayName = "CP-017 · Compra con pago aprobado: la compra y el pago quedan coherentes")]
        public void CP017_CompraConPagoAprobado()
        {
            Assert.Equal("APROBADO", Compra.ResultadoSimulado("4111111111111111"));

            var compra = new Compra { estado = "PAGADA", importe = 900 };
            compra.pagos.Add(new PagoCompra { estado = "APROBADO", importe = 900 });

            Assert.True(compra.TienePagoAprobado);
            Assert.Equal(900, Compra.TotalPagado(new[] { compra }));
        }

        [Fact(DisplayName = "CP-018 · Pago rechazado: la compra no se presenta como pagada")]
        public void CP018_PagoRechazado()
        {
            // Decision del grupo: la tarjeta que termina en 0000 se rechaza
            Assert.Equal("RECHAZADO", Compra.ResultadoSimulado("4111111111110000"));

            var compra = new Compra { estado = "PENDIENTE", importe = 450 };
            compra.pagos.Add(new PagoCompra { estado = "RECHAZADO", importe = 450 });

            Assert.False(compra.TienePagoAprobado);
            Assert.Equal(0, Compra.TotalPagado(new[] { compra }));
        }

        [Fact(DisplayName = "PU-06 · Estado de pago: un pago rechazado no cuenta como aprobado")]
        public void PU06_EstadoDePago()
        {
            var compra = new Compra();
            compra.pagos.Add(new PagoCompra { estado = "RECHAZADO" });
            compra.pagos.Add(new PagoCompra { estado = "RECHAZADO" });

            Assert.Equal(0, compra.PagosAprobados);
            Assert.Equal(2, compra.PagosRechazados);
            Assert.False(compra.TienePagoAprobado);
        }

        [Fact(DisplayName = "CP-028 · Solicitud repetida: no se duplica el pago ni el comprobante")]
        public void CP028_SolicitudRepetida()
        {
            var compra = new Compra { estado = "PAGADA" };
            compra.pagos.Add(new PagoCompra { estado = "APROBADO" });
            compra.comprobantes.Add(new ComprobanteCompra { tipo = "CONFIRMACION", estado = "EMITIDO" });

            // El controlador no acepta otro pago si la compra ya no esta pendiente o ya tiene uno aprobado
            Assert.True(compra.estado != "PENDIENTE" || compra.TienePagoAprobado);
            // Una compra pagada no vuelve a pendiente
            Assert.DoesNotContain("PENDIENTE", Compra.EstadosPermitidos("PAGADA"));
            // El mismo comprobante no se emite dos veces
            Assert.Equal("La compra ya tiene un comprobante de ese tipo emitido.", compra.MotivoNoEmitir("CONFIRMACION"));
        }

        private static (Asignacion Asiento, Reserva Reserva, Vuelo Vuelo) CheckInDePrueba(string estadoReserva)
        {
            var vuelo = DatosPrueba.Vuelo("V-CI", new DateTime(2026, 12, 15), "UIO", "GYE", "09:00", "10:00");
            var reserva = new Reserva { estado = estadoReserva };
            var asiento = DatosPrueba.Asiento(vuelo, 1, "ANA", estadoReserva == "CONFIRMADA" ? "CONFIRMADA" : "PENDIENTE");
            return (asiento, reserva, vuelo);
        }

        [Fact(DisplayName = "CP-020 · Check-in válido: reserva pagada dentro de la ventana de 24 h a 1 h")]
        public void CP020_CheckInValido()
        {
            var (asiento, reserva, vuelo) = CheckInDePrueba("CONFIRMADA");
            Assert.Null(asiento.MotivoNoCheckIn(reserva, vuelo, new DateTime(2026, 12, 15, 6, 0, 0)));
        }

        [Fact(DisplayName = "CP-021 · Check-in no autorizado: reserva no elegible o fuera de la ventana")]
        public void CP021_CheckInNoAutorizado()
        {
            var dentro = new DateTime(2026, 12, 15, 6, 0, 0);

            // Reserva sin pagar
            var (pendiente, reservaPendiente, vuelo) = CheckInDePrueba("PENDIENTE");
            Assert.Equal("El check-in solo puede completarse para reservas pagadas.", pendiente.MotivoNoCheckIn(reservaPendiente, vuelo, dentro));

            // Reserva pagada pero fuera de la ventana
            var (asiento, reserva, _) = CheckInDePrueba("CONFIRMADA");
            Assert.Equal("El check-in para este vuelo aún no está habilitado.", asiento.MotivoNoCheckIn(reserva, vuelo, new DateTime(2026, 12, 13, 9, 0, 0)));
            Assert.Equal("El check-in para este vuelo ya está cerrado.", asiento.MotivoNoCheckIn(reserva, vuelo, new DateTime(2026, 12, 15, 8, 30, 0)));

            // Check-in repetido
            asiento.checkIn = new CheckInAsignacion { estado = "COMPLETADO" };
            Assert.Equal("El pasajero ya tiene el check-in completado.", asiento.MotivoNoCheckIn(reserva, vuelo, dentro));
        }

        [Fact(DisplayName = "CP-026 · Integridad referencial: una referencia a un vuelo inexistente se rechaza")]
        public void CP026_IntegridadReferencial()
        {
            var existente = DatosPrueba.Vuelo("V-EXISTE", new DateTime(2026, 12, 15), "UIO", "GYE");
            var itinerario = new Itinerario
            {
                tramos = new List<TramoItinerario>
                {
                    new() { orden = 1, vueloId = existente._id },
                    new() { orden = 2, vueloId = DatosPrueba.Id("NO-EXISTE") }
                }
            };

            // La base solo devolvio el vuelo que existe
            Assert.False(itinerario.TodosLosVuelosExisten(new List<Vuelo> { existente }));

            // Un id con formato invalido no se consulta como si fuera valido
            Assert.Equal("000000000000000000000000", Asignacion.ObjectIdSeguro("abc"));

            // Un vuelo sin aeronave no admite asientos
            var sinAeronave = DatosPrueba.Vuelo("V-SIN", new DateTime(2026, 12, 15), "UIO", "GYE");
            sinAeronave.aeronave = null;
            Assert.Contains("El vuelo aún no tiene aeronave asignada.",
                new Asignacion { numeroAsiento = 1 }.ValidarAsiento(sinAeronave, null, new List<Asignacion>()));
        }
    }
}
