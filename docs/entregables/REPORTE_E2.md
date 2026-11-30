# Reporte del Entregable 2 — CR-02, CR-03 y CR-04

Repositorio: <https://github.com/ArchiAgustin/imprenta_collantes>
Versión base: `v1.0.1` (<https://github.com/ArchiAgustin/imprenta_collantes/releases/tag/v1.0.1>) · Versión objetivo: `v1.1.0`
Alcance: solo el módulo de identificación de clientes y proveedores (validación del documento, catálogos del formulario y tipos de documento).

> Las líneas citadas como «antes» corresponden a `IdentificacionService.cs` y `ValidadorDocumentoIdentidad.cs` de `v1.0.1`. Después de CR-01 están corridas respecto de las de `v1.0.0` que se citaron en el Entregable 1.

---

## 1. Cambios por CR

### CR-02 — Una sola regla para documento y duplicados (DRY)

**Problema (P2).** La validación «formato correcto → no duplicado» estaba escrita dos veces en `IdentificacionService.cs`: líneas 32-36 para el cliente y 68-72 para el proveedor. Además, `ValidadorDocumentoIdentidad.cs` tenía dos métodos con la misma expresión regular: `EsValidoCliente` (líneas 9-11) y `EsValidoProveedor` (líneas 13-17).

**Qué se cambió.** `ValidadorDocumentoIdentidad` quedó con una sola regla de longitud y un solo `EsValido`. `IdentificacionService` tiene un método privado común, `ValidarNumeroDocumentoAsync`, que usan los dos flujos. Cada flujo solo aporta su consulta de duplicados y sus mensajes, que no cambiaron.

**Principio aplicado:** DRY (*Don't Repeat Yourself*).

**Por qué mejora la mantenibilidad.** Antes, una regla nueva había que escribirla en dos lugares, y si se olvidaba uno, cliente y proveedor quedaban con reglas distintas. Ahora el orden «formato → duplicado» vive en un solo método, así que corregirlo una vez lo corrige para los dos.

Antes (cliente, `IdentificacionService.cs` 32-36; el proveedor repetía lo mismo en 68-72):
```csharp
else if (!ValidadorDocumentoIdentidad.EsValidoCliente(cliente.NumeroDocumento, tipo.Codigo))
    errors.AddModelError(nameof(cliente.NumeroDocumento), $"Ingresa un {(tipo.Codigo == "1" ? "DNI de 8" : "RUC de 11")} dígitos.");
else if (await db.Cliente.AnyAsync(item => item.IdDocumentoIdentidadTipo == tipo.IdDocumentoIdentidadTipo
    && item.NumeroDocumento == cliente.NumeroDocumento && item.IdCliente != excluirId))
    errors.AddModelError(nameof(cliente.NumeroDocumento), "Ya existe un cliente con este documento.");
```
Después (un solo método que usan cliente y proveedor):
```csharp
private static async Task ValidarNumeroDocumentoAsync(string? numero, string codigo, Func<Task<bool>> existeDuplicado,
    string mensajeFormato, string mensajeDuplicado, ModelStateDictionary errors)
{
    if (!ValidadorDocumentoIdentidad.EsValido(numero, codigo))
        errors.AddModelError(nameof(Cliente.NumeroDocumento), mensajeFormato);
    else if (await existeDuplicado())
        errors.AddModelError(nameof(Cliente.NumeroDocumento), mensajeDuplicado);
}
```

### CR-03 — Estrategias por tipo de documento e inyección de dependencias (OCP + IoC)

**Problema (P3).** El tipo de documento se decidía con `switch` e `if`: el `switch` de longitudes en `ValidadorDocumentoIdentidad.cs` (línea 15), el ternario DNI/RUC en las líneas 11 y 33 de `IdentificacionService.cs`, y listas fijas de códigos en las líneas 29, 63 y 96. Agregar un tipo obligaba a editar todo eso.

**Problema (P4).** `CargarCatalogosAsync(Controller controller, ...)` (líneas 93-114) recibía el controlador y llenaba su `ViewBag`, así que el servicio dependía de MVC.

**Qué se cambió.**
- `IReglaDocumento` (`Codigo`, `Longitud`, `MensajeError`, `MensajeProveedor`, `EsValido`) con las estrategias `ReglaDni` y `ReglaRuc`, registradas en `Program.cs`.
- `IdentificacionService` recibe `IEnumerable<IReglaDocumento>`, arma un diccionario por código y elige la regla sin `switch`. Los códigos que se aceptan y los que se muestran en los formularios salen de las reglas registradas.
- `CargarCatalogosAsync(string?)` devuelve el record `CatalogosIdentificacion`. Los controladores lo pasan a la vista y las vistas parciales lo leen en lugar de `ViewBag`. Se hizo completo; no quedó pendiente.

**Principios aplicados:** OCP (abierto a extensión, cerrado a modificación), patrón Estrategia e IoC con inyección de dependencias.

**Por qué mejora la mantenibilidad.** Cada tipo de documento es una clase pequeña que se puede probar sola. Un tipo nuevo se agrega con una clase y una línea en `Program.cs`, sin tocar el servicio que ya funciona, y CR-04 lo demuestra. El servicio ya no conoce los controladores ni `ViewBag`, así que se puede probar sin MVC y cambiar la vista no obliga a cambiar el servicio.

Antes (`ValidadorDocumentoIdentidad.cs` 13-17 e `IdentificacionService.cs` 93-97):
```csharp
public static bool EsValidoProveedor(string? numero, string codigo, out int longitud)
{
    longitud = codigo switch { "1" => 8, "4" => 9, _ => 11 };
    return numero is not null && Regex.IsMatch(numero, $@"^[0-9]{{{longitud}}}$", RegexOptions.CultureInvariant);
}

public async Task CargarCatalogosAsync(Microsoft.AspNetCore.Mvc.Controller controller, string? codigo)
{
    controller.ViewBag.TiposDocumento = await db.DocumentoIdentidadTipos.AsNoTracking()
        .Where(item => item.Estado && !item.Eliminado && (item.Codigo == "1" || item.Codigo == "4" || item.Codigo == "6"))
```
Después (`ReglasDocumento.cs`, `IdentificacionService.cs` y `Program.cs`):
```csharp
public sealed class ReglaDni : ReglaDocumentoNumerica
{
    public override string Codigo => "1";
    public override int Longitud => 8;
    public override string MensajeError => "Ingresa un DNI de 8 dígitos.";
}
// IdentificacionService(ApplicationDbContext db, IEnumerable<IReglaDocumento> reglas)
private readonly Dictionary<string, IReglaDocumento> _reglas = reglas.ToDictionary(regla => regla.Codigo);
var regla = _reglas[tipo.Codigo];                       // sin switch
public async Task<CatalogosIdentificacion> CargarCatalogosAsync(string? codigo) { ... }
// Program.cs
builder.Services.AddSingleton<IReglaDocumento, ReglaDni>();
builder.Services.AddSingleton<IReglaDocumento, ReglaRuc>();
```

### CR-04 — Carné de extranjería (perfectivo)

**Problema.** No se podían registrar clientes con carné de extranjería. El formulario de clientes mostraba la opción CE, pero el servidor la rechazaba porque la lista fija de la línea 29 de `IdentificacionService.cs` solo aceptaba `"1"` y `"6"`.

**Qué se cambió.** Una clase nueva, `ReglaCarneExtranjeria` (código `4`, 9 dígitos), y **una línea** en `Program.cs`. No se modificaron `IdentificacionService`, `ReglaDni` ni `ReglaRuc`: el diff de este CR solo toca esos dos archivos de la aplicación, más las pruebas, la ficha y un script SQL opcional.

**Formato elegido: 9 dígitos numéricos.** Es el número del carné que emite Migraciones y la longitud que el sistema ya usaba para proveedores con CE en `v1.0.1`, así que los CE ya registrados siguen siendo válidos. SUNAT admite hasta 12 caracteres alfanuméricos; para aceptar eso bastaría con cambiar esta única clase.

**Catálogo.** No se cambió el esquema ni se agregó una migración. El código 4 ya se usaba para proveedores y viene en el catálogo 06 de SUNAT importado con `scripts/Import-FacturunaCatalogos.ps1`. Para una base donde falte, `scripts/Apply-CR04-CarneExtranjeria.sql` inserta la fila solo si no existe. Se ejecuta a mano, después de un respaldo.

**Principio aplicado:** OCP. La funcionalidad nueva se agregó por extensión, no por modificación.

**Por qué mejora la mantenibilidad.** Muestra que, gracias a CR-03, agregar un tipo de documento es de bajo riesgo: el código ya probado de DNI y RUC no se tocó y las 89 pruebas anteriores siguieron en verde.

Antes (`IdentificacionService.cs` 27-31 en `v1.0.1`: CE no se aceptaba para clientes):
```csharp
var tipo = await db.DocumentoIdentidadTipos.AsNoTracking()
    .FirstOrDefaultAsync(item => item.IdDocumentoIdentidadTipo == cliente.IdDocumentoIdentidadTipo
        && item.Estado && !item.Eliminado && (item.Codigo == "1" || item.Codigo == "6"));
if (tipo is null)
    errors.AddModelError(nameof(cliente.IdDocumentoIdentidadTipo), "Selecciona DNI o RUC.");
```
Después (todo el cambio de la aplicación):
```csharp
public sealed class ReglaCarneExtranjeria : ReglaDocumentoNumerica
{
    public override string Codigo => "4";
    public override int Longitud => 9;
    public override string MensajeError => "Ingresa un carné de extranjería de 9 dígitos.";
}
// Program.cs
builder.Services.AddSingleton<IReglaDocumento, ReglaCarneExtranjeria>(); // CR-04
```

---

## 2. Pruebas

Comando: `dotnet test ProyectoFinal.sln` (.NET SDK 8.0.428, EF Core InMemory, sin SQL Server).

| Momento | Total | Correctas | Con error | Omitidas |
|---|---|---|---|---|
| Base `develop` (v1.0.1) | 78 | 78 | 0 | 0 |
| Después de CR-02 | 81 | 81 | 0 | 0 |
| Después de CR-03 | 89 | 89 | 0 | 0 |
| Después de CR-04 | 95 | 95 | 0 | 0 |

La compilación de la solución terminó con 0 advertencias. Las 78 pruebas existentes siguieron en verde después de cada CR. En CR-03 solo se cambió el constructor del servicio en dos archivos de prueba (`ValidadorDocumentoCaracterizacionTests.cs` y `ControlDuplicadosDocumentoTests.cs`); sus aserciones no cambiaron.

Pruebas nuevas, con el resultado obtenido en la ejecución filtrada de las 22 pruebas del módulo:

| CR | Prueba | Esperado | Obtenido | Estado |
|---|---|---|---|---|
| CR-02 | `ClienteConDocumentoRepetidoMuestraMensajeDeDuplicado` | «Ya existe un cliente con este documento.» | Igual | Correcta |
| CR-02 | `ClienteEditadoConSuMismoDocumentoNoEsDuplicado` | Sin errores | Sin errores | Correcta |
| CR-02 | `ProveedorConDocumentoRepetidoMuestraMensajeDeDuplicado` | «Ya existe un proveedor con este documento.» | Igual | Correcta |
| CR-03 | `ReglaDniAceptaSoloOchoDigitos("12345678")` | Válido | Válido | Correcta |
| CR-03 | `ReglaDniAceptaSoloOchoDigitos("1234567")` | Inválido | Inválido | Correcta |
| CR-03 | `ReglaDniAceptaSoloOchoDigitos("1234567A")` | Inválido | Inválido | Correcta |
| CR-03 | `ReglaRucAceptaSoloOnceDigitos("20123456789")` | Válido | Válido | Correcta |
| CR-03 | `ReglaRucAceptaSoloOnceDigitos("2012345678")` | Inválido | Inválido | Correcta |
| CR-03 | `ReglaRucAceptaSoloOnceDigitos(null)` | Inválido | Inválido | Correcta |
| CR-03 | `ServicioUsaLaReglaInyectadaSegunElCodigoDelTipo` (doble `ReglaFalsa`) | Mensaje de la regla falsa | Igual | Correcta |
| CR-03 | `TipoSinReglaRegistradaNoSeAceptaNiSeOfrece` | «Selecciona DNI o RUC.» y catálogo `1`, `6` | Igual | Correcta |
| CR-04 | `CeDeNueveDigitosEsValido` (" 001234567 ") | Válido, normalizado a 001234567 | Igual | Correcta |
| CR-04 | `CeConFormatoIncorrectoMuestraSuMensaje("12345678")` | «Ingresa un carné de extranjería de 9 dígitos.» | Igual | Correcta |
| CR-04 | `CeConFormatoIncorrectoMuestraSuMensaje("1234567890")` | Igual al anterior | Igual | Correcta |
| CR-04 | `CeConFormatoIncorrectoMuestraSuMensaje("00123456A")` | Igual al anterior | Igual | Correcta |
| CR-04 | `ProveedorConCeConservaSuMensajeAnterior` | «Ingresa un documento de 9 dígitos.» | Igual | Correcta |
| CR-04 | `UsuarioRegistraUnClienteConCeDesdeElFormulario` (login, GET y POST `/Clientes/Create`) | Redirección y cliente guardado con CE | Igual | Correcta |

Las 5 pruebas de caracterización de CR-01 (DNI y RUC válidos e inválidos, normalización) también pasaron después de cada CR.

---

## 3. Historial

Commits del Entregable 2 (`git log --oneline develop..docs/E2-cierre`, antes de agregar este reporte):

```
edc24c1 docs(cambios): registrar CR-02 a CR-04 en el CHANGELOG para v1.1.0
5ece75c feat(identificacion): soportar carné de extranjería como tipo de documento (CR-04)
ff0ba11 refactor(identificacion): estrategias por tipo de documento e inyección de dependencias (CR-03)
b574222 refactor(identificacion): unificar regla de documento y duplicados (CR-02)
```

Este reporte se agrega en un commit posterior de la rama `docs/E2-cierre`.

| Rama | Contenido | Pull Request | Revisión | Merge commit |
|---|---|---|---|---|
| `refactor/CR-02-regla-documento-unica` | CR-02 (`b574222`) | [PR #7](https://github.com/ArchiAgustin/imprenta_collantes/pull/7) | Ulloa Ruiz (aprobación registrada después de la integración) | `2d2476c` |
| `refactor/CR-03-estrategias-documento` | CR-03 (`ff0ba11`) | [PR #8](https://github.com/ArchiAgustin/imprenta_collantes/pull/8) | Peralta Garcia (aprobó antes de la integración) | `c6f097f` |
| `feature/CR-04-carne-extranjeria` | CR-04 (`5ece75c`) | [PR #9](https://github.com/ArchiAgustin/imprenta_collantes/pull/9) | Ulloa Ruiz (aprobación registrada 13 s después de la integración) | `d9b08af` |
| `docs/E2-cierre` | CHANGELOG y este reporte | [PR #10](https://github.com/ArchiAgustin/imprenta_collantes/pull/10) | Sin revisión: solo documentación, integrado por Collantes Correa | — |
| `develop` → `main` | Publicación de v1.1.0 | [PR #11](https://github.com/ArchiAgustin/imprenta_collantes/pull/11) | Requiere la aprobación de otro integrante: la rama `main` está protegida | — |

Los tres PR tuvieron `build-and-test` en verde antes de integrarse: [81 pruebas](https://github.com/ArchiAgustin/imprenta_collantes/actions/runs/46453198052) (PR #7), [89](https://github.com/ArchiAgustin/imprenta_collantes/actions/runs/46457239934) (PR #8) y [95](https://github.com/ArchiAgustin/imprenta_collantes/actions/runs/46510840963) (PR #9).

Release `v1.1.0`: <https://github.com/ArchiAgustin/imprenta_collantes/releases/tag/v1.1.0> (etiqueta anotada sobre el merge de `develop` en `main`).

> Los hashes cambian solo si los PR se integran con «Squash and merge». Usen **«Create a merge commit»**, como en el Entregable 1.

---

## 4. Archivos creados o modificados

| Archivo | Estado | CR |
|---|---|---|
| `ProyectoFinal/Services/ValidadorDocumentoIdentidad.cs` | Modificado | CR-02, CR-03 |
| `ProyectoFinal/Services/IdentificacionService.cs` | Modificado | CR-02, CR-03 |
| `ProyectoFinal/Services/ReglasDocumento.cs` | Nuevo | CR-03 |
| `ProyectoFinal/Services/CatalogosIdentificacion.cs` | Nuevo | CR-03 |
| `ProyectoFinal/Services/ReglaCarneExtranjeria.cs` | Nuevo | CR-04 |
| `ProyectoFinal/Program.cs` | Modificado | CR-03, CR-04 |
| `ProyectoFinal/Controllers/ClientesController.cs` | Modificado | CR-03 |
| `ProyectoFinal/Controllers/ProveedorsController.cs` | Modificado | CR-03 |
| `ProyectoFinal/Views/Shared/_ClienteFormFields.cshtml` | Modificado | CR-03 |
| `ProyectoFinal/Views/Shared/_ProveedorFormFields.cshtml` | Modificado | CR-03 |
| `ProyectoFinal/Views/Shared/_UbigeoFields.cshtml` | Modificado | CR-03 |
| `ProyectoFinal.Tests/ControlDuplicadosDocumentoTests.cs` | Nuevo | CR-02 |
| `ProyectoFinal.Tests/ReglasDocumentoTests.cs` | Nuevo | CR-03 |
| `ProyectoFinal.Tests/CarneExtranjeriaAceptacionTests.cs` | Nuevo | CR-04 |
| `ProyectoFinal.Tests/ValidadorDocumentoCaracterizacionTests.cs` | Modificado (solo el constructor) | CR-03 |
| `scripts/Apply-CR04-CarneExtranjeria.sql` | Nuevo | CR-04 |
| `docs/cambios/CR-02.md`, `CR-03.md`, `CR-04.md` | Modificados (estado «Cerrada») | Cierre |
| `CHANGELOG.md` | Modificado (`[1.1.0]`) | Cierre |
| `docs/entregables/REPORTE_E2.md` | Nuevo | Cierre |

---

## 5. Instrucciones

**Requisitos:** .NET SDK 8 y SQL Server (la instancia del equipo es `.\MSSQLSERVER01`, SQL Server 2025).

1. Clonar:
   ```bash
   git clone https://github.com/ArchiAgustin/imprenta_collantes.git
   cd imprenta_collantes
   git switch main
   ```
2. Base de datos: `ProyectoFinal/appsettings.json` apunta a `Server=.\MSSQLSERVER01;Database=imprentacollantesbd` con autenticación de Windows. Para una base nueva, aplicar las migraciones de forma explícita (el arranque normal no migra):
   ```bash
   dotnet run --project ProyectoFinal/ProyectoFinal.csproj -- --migrate-only
   ```
   En una base existente, primero hay que hacer un respaldo. Para confirmar que existe el tipo CE (código 4), y agregarlo solo si falta:
   ```bash
   sqlcmd -S .\MSSQLSERVER01 -d imprentacollantesbd -E -C -i scripts\Apply-CR04-CarneExtranjeria.sql
   ```
   Opcional: crear un administrador inicial con user-secrets `BootstrapAdmin:Email` y `BootstrapAdmin:Password`. No se guardan en el repositorio.
3. Ejecutar la aplicación y abrir `http://localhost:5092`:
   ```bash
   dotnet run --project ProyectoFinal/ProyectoFinal.csproj --launch-profile http
   ```
4. Ejecutar las pruebas (usan EF InMemory y no necesitan SQL Server):
   ```bash
   dotnet test ProyectoFinal.sln
   ```

---

## 6. Limitaciones y mejoras futuras

- **Mensajes que todavía nombran solo DNI y RUC.** «Selecciona DNI o RUC.», el texto inicial del selector y «Selecciona un tipo de documento e ingresa un RUC de 11 dígitos.» no se cambiaron, porque la regla del entregable era conservar los mensajes. Se podrían generar a partir de las reglas registradas.
- **Reglas de negocio propias del RUC.** La dirección y el ubigeo obligatorios para cliente con RUC, la columna `Ruc` del proveedor, la columna `Dni` del cliente y la compatibilidad con formularios antiguos que solo envían `Ruc` siguen preguntando por el código `"6"` o `"1"`. No son reglas de formato del documento; se podrían pasar a propiedades de `IReglaDocumento` (por ejemplo, `ExigeDireccion`).
- **Mensaje distinto para proveedor.** Se agregó `MensajeProveedor` para conservar el texto del proveedor («Ingresa un documento de N dígitos.»), que en v1.0.1 era diferente al del cliente. Unificar los mensajes simplificaría la interfaz.
- **Catálogos por `ViewData`.** El servicio devuelve un objeto tipado, pero el controlador lo entrega por `ViewData` para no cambiar los modelos de las vistas (`Cliente` y `Proveedor`). Lo ideal sería un *ViewModel* por formulario.
- **Formato del CE.** Solo se aceptan 9 dígitos numéricos; no se aceptan los formatos alfanuméricos de hasta 12 caracteres que admite SUNAT.
- **Estado intermedio entre CR-03 y CR-04.** Con CR-03 integrado y CR-04 todavía no, `develop` no ofrecía CE a los proveedores. CR-04 lo restituye dentro de la misma versión y ninguna versión publicada quedó sin CE.
- **Base de datos local no verificada.** Durante el trabajo no se pudo conectar a `.\MSSQLSERVER01` (la instancia no respondía), así que no se confirmó que la base local tenga el tipo CE activo; para eso está el script. La aplicación se verificó con las pruebas de integración (`WebApplicationFactory` con InMemory), no ejecutándola a mano contra SQL Server.
- **Dos consultas de duplicados.** Cliente y proveedor comparten la regla, pero cada uno sigue consultando su propia tabla; es lo esperado.

---

## 7. Capturas sugeridas

1. **Ramas:** `https://github.com/ArchiAgustin/imprenta_collantes/branches`, con las ramas `refactor/CR-02-…`, `refactor/CR-03-…`, `feature/CR-04-…` y `docs/E2-cierre`.
2. **Commits de E2:** `https://github.com/ArchiAgustin/imprenta_collantes/commits/main`, con los 4 commits de Peter y los merges de los PR.
3. **Gráfico de ramas:** `https://github.com/ArchiAgustin/imprenta_collantes/network`.
4. **Un PR por CR:** la pestaña *Conversation* de cada PR, con el título, el estado **Merged**, el cuadro «… approved these changes» de otro integrante y los checks en verde. Para mostrar una revisión hecha antes de integrar, usar el [PR #8](https://github.com/ArchiAgustin/imprenta_collantes/pull/8), aprobado por HugoAPG96 antes del merge.
5. **Diff de CR-04:** la pestaña *Files changed* del PR de CR-04, para que se vea que solo cambian `ReglaCarneExtranjeria.cs` y una línea de `Program.cs`, más pruebas, ficha y script. Es la evidencia del OCP.
6. **GitHub Actions:** el paso *Ejecutar pruebas* de cada PR, con `Total tests` 81, 89 y 95, y `Passed` igual al total.
7. **Pruebas locales:** la terminal con `dotnet test ProyectoFinal.sln` terminando en «Correctas! … Superado: 95, Total: 95».
8. **Aplicación:** el formulario `http://localhost:5092/Clientes/Create` con «CE» en *Tipo de documento*, el mensaje «Ingresa un carné de extranjería de 9 dígitos.» con un número de 8 dígitos y el cliente con CE en la lista `/Clientes`.
9. **Release:** `https://github.com/ArchiAgustin/imprenta_collantes/releases/tag/v1.1.0` y la lista de etiquetas en `/tags` (v1.0.0, v1.0.1 y v1.1.0).
