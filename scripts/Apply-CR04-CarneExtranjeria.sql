-- CR-04: asegura que exista el tipo de documento "Carné de extranjería" (código 4, catálogo 06 de SUNAT).
-- Idempotente: no cambia el esquema y solo inserta la fila si falta. Si ya existe (por ejemplo,
-- importada con Import-FacturunaCatalogos.ps1), solo la muestra.
-- Uso (después de un respaldo): sqlcmd -S .\MSSQLSERVER01 -d imprentacollantesbd -E -C -i scripts\Apply-CR04-CarneExtranjeria.sql
SET NOCOUNT ON;

IF NOT EXISTS (SELECT 1 FROM dbo.documentoidentidad_tipo WHERE codigo = N'4')
BEGIN
    INSERT INTO dbo.documentoidentidad_tipo (codigo, nombre, abreviatura, longitud, estado, eliminado, fecha_crea)
    VALUES (N'4', N'Carné de extranjería', N'CE', 9, 1, 0, SYSUTCDATETIME());
    PRINT 'CR-04: se agregó el tipo de documento CE (código 4).';
END
ELSE
    PRINT 'CR-04: el tipo de documento CE (código 4) ya existía; no se modificó.';

SELECT iddocumentoidentidadtipo, codigo, nombre, abreviatura, longitud, estado, eliminado
FROM dbo.documentoidentidad_tipo
WHERE codigo IN (N'1', N'4', N'6')
ORDER BY codigo;
