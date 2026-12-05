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
| CP-001 | Registro válido | Unitaria e integración | `CP001_RegistroValido`, `CP001_RegistroPublicoSoloPasajero` | ✅ Aprobado (ver nota 4) |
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
| CP-005 | Búsqueda por origen, destino y fecha (Alta) — `CP005_BusquedaPorOrigenDestinoYFecha`, `CP005_BusquedaValida` | ✅ Aprobado |
| CP-007 | Verificación de horarios | ✅ Aprobado |
| CP-014 | Datos obligatorios del pasajero | ✅ Aprobado |
| CP-016 | Consulta de reservas propias (Alta) — `CP016_ConsultaDeReservasPropias` | ✅ Aprobado |
| CP-019 | Cancelación libera los asientos | ✅ Aprobado |
| CP-020 | Check-in válido | ✅ Aprobado |
| CP-022 | Consulta de comprobante (Alta) — `CP022_ConsultaDeComprobante` | ✅ Aprobado |
| CP-023 | Asistencia desde counter (Alta) — `CP023_AsistenciaDesdeCounter` | ✅ Aprobado |
| CP-024 | Gestión administrativa (Alta) — `CP024_GestionAdministrativa` | ✅ Aprobado |
| CP-025 | Reporte de ocupación (Media) — `CP025_ReporteDeOcupacion`, `CP025_ReporteDeOcupacionEnServidor` | ✅ Aprobado |
| CP-029 | Diseño adaptable (Alta) — manual: escritorio, tablet y móvil | ✅ Aprobado (manual, ver informe) |
| CP-030 | Accesibilidad básica (Media) — manual: teclado y etiquetas | ✅ Aprobado (manual, ver informe) |
| CP-032 | Trazabilidad (Alta) — RF-049 | ❌ Rechazado (ver nota 7) |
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

**Total xUnit: 44 pruebas ejecutadas, 44 aprobadas, 0 rechazadas.**

**Manuales:** CP-001 (creación real de la cuenta), CP-013 (dos navegadores), CP-029, CP-030 y CP-031, con evidencia en el informe. **Rechazado:** CP-032.

## Notas

1. **CP-013 — hallazgo:** la prueba xUnit verifica la regla de la aplicación: el asiento se vuelve a validar antes de guardar, y el segundo pedido se rechaza. Pero al revisar la colección `asignaciones` de MongoDB solo existen estos índices: `_id`, `idSql` (único), `vueloId`, `pasajeroId` y `reservaId`. **No existe el índice único `{ vueloId, numeroAsiento }`** que propone el enunciado (11.3.6 y 11.3.8), así que la base de datos por sí sola no impide dos asientos iguales. La aplicación lo controla con una **revalidación posterior y compensación** (`ServicioViaje.RegistrarReservaAsync`): después de guardar, vuelve a revisar el vuelo; si otro cliente tomó el mismo asiento, deshace su reserva y muestra "El asiento … ya no está disponible". Si los dos pedidos llegan exactamente al mismo instante, pueden deshacerse los dos (ninguno obtiene el asiento), pero no hay sobreventa. El resultado de la prueba manual con dos navegadores se registra en el informe. Según la Fase 5, la falta del índice se documenta y no se corrige en esta entrega.
2. **CP-031:** restaurar un respaldo no se puede probar con xUnit. Se verifica a mano con `mongodump` / `mongorestore` y un respaldo de SQL Server, y se adjunta la evidencia en el informe.
3. **Comprobantes en PDF — observación:** en el menú Comprobantes, la tabla muestra el botón «Descargar PDF» solo en el comprobante de venta académico (`ACAD-`) y en la nota de crédito; en la confirmación (`CNF-`) lo oculta porque no muestra importe (`ComprobanteCompra.MuestraImporte`). Pero al pulsar «Visualizar» en esa misma confirmación, la vista previa (`Views/Comprobante/_Vista.cshtml`) sí muestra «Descargar PDF» y lo genera. El comportamiento es inconsistente entre la lista y la vista previa. Se documenta y no se corrige en esta entrega.
4. **CP-001:** las pruebas xUnit validan las reglas del formulario de registro y que el registro público solo ofrece el rol Pasajero; no crean cuentas. La creación real de la cuenta se verifica a mano (registrar un usuario nuevo e iniciar sesión con él) y se adjunta la captura en el informe.
5. **Menú «Administración» visible para clientes — observación:** el rol Pasajero recibe en `RolesUsuarios.cs` los permisos `Vuelos.Ver` e `Itinerarios.Ver`. Por eso `cliente1` y `cliente2` ven el menú «Administración» con «Vuelos» e «Itinerarios» y pueden abrir esos listados en modo consulta. No pueden crear, editar ni eliminar (esas acciones exigen otros permisos) y siguen sin acceso a Panel, Usuarios, Roles, Permisos ni Catálogos, por lo que CP-004 se cumple. Aun así, un cliente ve una opción con nombre administrativo. Se documenta y no se corrige en esta entrega.
6. **MOD-12 Dashboard:** se excluyó en la primera entrega y se agregó en esta como módulo obligatorio de la segunda entrega (no es una corrección derivada de las pruebas). Está en `Admin/Dashboard`, solo para Superusuario y Administrador, y muestra con datos actuales de MongoDB la ocupación de los vuelos de los próximos 7 días, las reservas activas, las compras recientes con el total pagado de los últimos 30 días y el estado de la flota. No tiene casos de prueba en esta fase.
7. **CP-032 Trazabilidad — rechazado:** RF-049 pide registrar quién hizo cada operación importante y cuándo. El sistema no tiene una colección de auditoría en MongoDB ni un registro equivalente, así que la trazabilidad no se puede verificar. Según la Fase 5, se documenta como rechazado y no se corrige en esta entrega.
8. **Login federado (MOD-13) — observación:** en `Program.cs`, los proveedores Microsoft y GitHub no tienen el evento `OnRemoteFailure`. Si el usuario pulsa «Cancelar» en la pantalla del proveedor o el inicio falla allí, la aplicación muestra una página de error («Access was denied by the resource owner…») en lugar de volver al inicio de sesión con un mensaje. La revisión de `remoteError` de `ExternalLogin.cshtml.cs` no cubre este caso porque el fallo ocurre antes. El inicio de sesión correcto con los dos proveedores sí funciona. Se documenta y no se corrige en esta entrega.
9. Según las instrucciones de la Fase 5, los errores encontrados se documentan aquí y no se corrigen en esta entrega.
