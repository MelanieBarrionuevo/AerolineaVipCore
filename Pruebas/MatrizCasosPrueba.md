# Matriz de casos de prueba — Segunda entrega, Segundo Parcial

Proyecto de pruebas: `Pruebas/AerolineaVip.Pruebas` (xUnit, .NET 9). Código generado con IA a partir de los casos de la sección 13.7 del enunciado.

## Cómo ejecutar

- Visual Studio: **Prueba → Explorador de pruebas → Ejecutar todas**.
- Consola, desde la raíz del repositorio: `dotnet test Pruebas/AerolineaVip.Pruebas`.

Las **pruebas unitarias** no usan base de datos: arman los datos en memoria (`DatosPrueba.cs`).
Las **pruebas de integración** (`PruebasIntegracion.cs`) levantan la aplicación en memoria y necesitan SQL Server y MongoDB encendidos, con los usuarios de prueba (`superadmin` y `cliente1`, clave `123`). Solo inician sesión y consultan: no crean ni modifican datos.

## Casos de prioridad Crítica

| ID | Escenario | Tipo | Prueba | Resultado |
|---|---|---|---|---|
| CP-002 | Inicio de sesión válido | Integración | `CP002_InicioDeSesionValido` | ✅ Aprobado |
| CP-003 | Credenciales incorrectas | Integración | `CP003_CredencialesIncorrectas` | ✅ Aprobado |
| CP-004 | Acceso administrativo indebido | Integración y unitaria | `CP004_AccesoAdministrativoIndebido`, `CP004_ProteccionDeControladores` | ✅ Aprobado |
| CP-006 | Día de operación no válido | Unitaria e integración | `CP006_DiaDeOperacionNoValido`, `CP006_BusquedaEnDiaQueNoOpera` | ✅ Aprobado |
| CP-008 | Viaje a Galápagos con escala (4 tramos en orden) | Unitaria | `CP008_GalapagosCuatroTramosEnOrden` | ✅ Aprobado |
| CP-009 | Límite de siete asientos | Unitaria | `CP009_LimiteDeSieteAsientos` | ✅ Aprobado |
| CP-010 | Asignación de aeronave con conflicto horario | Unitaria | `CP010_ConflictoHorarioDeAeronave` | ✅ Aprobado |
| CP-011 | Aeronave no disponible | Unitaria | `CP011_AeronaveNoDisponible` | ✅ Aprobado |
| CP-012 | Asiento ya ocupado | Unitaria | `CP012_AsientoYaOcupado` | ✅ Aprobado |
| CP-013 | Solicitudes concurrentes del último asiento | Unitaria | `CP013_SolicitudesConcurrentes` | ✅ Aprobado (ver nota 1) |
| CP-015 | Creación de reserva | Unitaria | `CP015_CreacionDeReserva` | ✅ Aprobado |
| CP-017 | Compra con pago aprobado | Unitaria | `CP017_CompraConPagoAprobado` | ✅ Aprobado |
| CP-018 | Pago rechazado | Unitaria | `CP018_PagoRechazado` | ✅ Aprobado |
| CP-021 | Check-in no autorizado | Unitaria | `CP021_CheckInNoAutorizado` | ✅ Aprobado |
| CP-026 | Integridad referencial | Unitaria | `CP026_IntegridadReferencial` | ✅ Aprobado |
| CP-027 | Validación en servidor | Unitaria e integración | `CP027_ValidacionEnServidor`, `CP027_BusquedaInvalidaEnServidor` | ✅ Aprobado |
| CP-028 | Solicitud repetida | Unitaria | `CP028_SolicitudRepetida` | ✅ Aprobado |
| CP-031 | Restauración de respaldo | Manual | — | ⚠️ No automatizado (ver nota 2) |

## Otros casos incluidos

| ID | Escenario | Resultado |
|---|---|---|
| CP-007 | Verificación de horarios | ✅ Aprobado |
| CP-014 | Datos obligatorios del pasajero | ✅ Aprobado |
| CP-019 | Cancelación libera los asientos | ✅ Aprobado |
| CP-020 | Check-in válido | ✅ Aprobado |
| RF-017 | Pasajero repetido en el mismo vuelo | ✅ Aprobado |
| MOD-03 | Colores del mapa de asientos | ✅ Aprobado |

## Pruebas unitarias conceptuales (13.3)

| ID | Componente | Resultado |
|---|---|---|
| PU-01 | Capacidad de aeronave | ✅ Aprobado |
| PU-02 | Validación de itinerario | ✅ Aprobado |
| PU-03 | Continuidad de tramos | ✅ Aprobado |
| PU-04 | Validación de asiento | ✅ Aprobado |
| PU-05 | Estado de reserva | ✅ Aprobado |
| PU-06 | Estado de pago | ✅ Aprobado |
| PU-07 | Permisos | ✅ Aprobado |
| PU-08 | Validación de datos | ✅ Aprobado |

**Total: 34 pruebas ejecutadas, 34 aprobadas, 0 rechazadas.**

## Notas

1. **CP-013 — hallazgo:** la prueba xUnit verifica la regla de la aplicación: el asiento se vuelve a validar antes de guardar, y el segundo pedido se rechaza. Pero al revisar la colección `asignaciones` de MongoDB solo existen estos índices: `_id`, `idSql` (único), `vueloId`, `pasajeroId` y `reservaId`. **No existe el índice único `{ vueloId, numeroAsiento }`** que propone el enunciado (11.3.6 y 11.3.8), así que la base de datos por sí sola no impide dos asientos iguales. La aplicación lo controla con una **revalidación posterior y compensación** (`ServicioViaje.RegistrarReservaAsync`): después de guardar, vuelve a revisar el vuelo; si otro cliente tomó el mismo asiento, deshace su reserva y muestra "El asiento … ya no está disponible". Si los dos pedidos llegan exactamente al mismo instante, pueden deshacerse los dos (ninguno obtiene el asiento), pero no hay sobreventa. El resultado de la prueba manual con dos navegadores se registra en el informe. Según la Fase 5, la falta del índice se documenta y no se corrige en esta entrega.
2. **CP-031:** restaurar un respaldo no se puede probar con xUnit. Se verifica a mano con `mongodump` / `mongorestore` y un respaldo de SQL Server, y se adjunta la evidencia en el informe.
3. **Comprobantes en PDF — observación:** en el menú Comprobantes, la tabla muestra el botón «Descargar PDF» solo en el comprobante de venta académico (`ACAD-`) y en la nota de crédito; en la confirmación (`CNF-`) lo oculta porque no muestra importe (`ComprobanteCompra.MuestraImporte`). Pero al pulsar «Visualizar» en esa misma confirmación, la vista previa (`Views/Comprobante/_Vista.cshtml`) sí muestra «Descargar PDF» y lo genera. El comportamiento es inconsistente entre la lista y la vista previa. Se documenta y no se corrige en esta entrega.
4. Según las instrucciones de la Fase 5, los errores encontrados se documentan aquí y no se corrigen en esta entrega.
