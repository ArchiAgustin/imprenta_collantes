# Changelog

Todos los cambios relevantes del proyecto se registran en este archivo.
Formato basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y [versionado semántico](https://semver.org/lang/es/).

## [Sin publicar]

## [1.1.0] - pendiente de publicación

### Añadido
- CR-03: interfaz `IReglaDocumento` con las estrategias `ReglaDni` y `ReglaRuc`, registradas en `Program.cs` e inyectadas en `IdentificacionService` (OCP + IoC).
- CR-03: `CatalogosIdentificacion`, un objeto tipado con los catálogos del formulario.
- CR-04: carné de extranjería (CE, código 4, 9 dígitos) para clientes y proveedores mediante la nueva estrategia `ReglaCarneExtranjeria`, sin modificar `IdentificacionService`, `ReglaDni` ni `ReglaRuc`.
- CR-04: script idempotente `scripts/Apply-CR04-CarneExtranjeria.sql` por si a una base le falta el tipo CE en el catálogo.
- Pruebas: 3 de duplicados (CR-02), 8 de estrategias (CR-03) y 6 de aceptación de CE (CR-04). Total: 95.

### Cambiado
- CR-02: cliente y proveedor usan una sola regla de longitud (`ValidadorDocumentoIdentidad`) y un solo método de validación de formato y duplicados (DRY).
- CR-03: `CargarCatalogosAsync` ya no recibe el `Controller` ni usa `ViewBag`; los controladores entregan el objeto tipado a la vista.
- CR-03: el formulario de clientes ofrece solo los tipos que el servidor acepta.

### Corregido
- CR-04: el formulario de clientes mostraba la opción CE, pero el servidor la rechazaba con «Selecciona DNI o RUC.».

## [1.0.1] - 2026-11-15

### Añadido
- CR-00: guía de contribución (`CONTRIBUTING.md`), registro de cambios, fichas de solicitudes de cambio en `docs/cambios/` y pipeline de GitHub Actions que ejecuta las pruebas con .NET 8.
- CR-00: documentación de la arquitectura del módulo de identificación (`docs/arquitectura.md`).
- CR-01: 5 pruebas de caracterización de DNI y RUC (`ValidadorDocumentoCaracterizacionTests.cs`).

### Cambiado
- CR-01: la validación de formato y la normalización del documento se extraen de `IdentificacionService` a la nueva clase `ValidadorDocumentoIdentidad` (SRP). Sin cambios de comportamiento ni de mensajes.

## [1.0.0] - 2026-11-14

### Añadido
- Línea base del sistema Imprenta Collantes: gestión de clientes, proveedores, productos, cotizaciones, ventas y pedidos (ASP.NET Core 8 MVC, EF Core 8, SQL Server).
