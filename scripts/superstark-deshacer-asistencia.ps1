# ============================================================
#  AUKA - Deshacer el arreglo de asistencia de Superstark
#  Solo para el Colegio Superstark (datos de prueba). Madre del Rosario no se toca.
#  1. Respaldo de AukaProd (si falla, no sigue)
#  2. Ejecuta scripts\sql\superstark_deshacer_asistencia.sql en AukaProd con psql
#  Uso (terminal de Visual Studio, desde la carpeta EduNexus):
#    powershell -ExecutionPolicy Bypass -File scripts\superstark-deshacer-asistencia.ps1
# ============================================================
. "$PSScriptRoot\auka-comun.ps1"

& "$PSScriptRoot\respaldo.ps1"
if ($LASTEXITCODE -ne 0) { Escribir 'No sigo porque el respaldo falló. No se cambió nada.' 'Red'; exit 1 }

$bin = Get-PgBin
Set-PgPassword
$env:PGCLIENTENCODING = 'UTF8'
$ErrorActionPreference = 'Continue'   # psql escribe avisos (NOTICE) que no son errores
$sql = Join-Path $PSScriptRoot 'sql\superstark_deshacer_asistencia.sql'

Escribir 'Dejando la asistencia de Superstark como estaba antes del arreglo...' 'Cyan'
& "$bin\psql.exe" -h localhost -U postgres -d $BaseProd -v ON_ERROR_STOP=1 -f $sql
if ($LASTEXITCODE -ne 0) { Escribir 'ERROR: no se aplicó (todo quedó como estaba). Copia el mensaje rojo de arriba y mándaselo a Claude.' 'Red'; exit 1 }

# Resumen: cuántos alumnos/as de básica y media quedan bajo 85%, entre 85% y 90%, y sobre 90%
& "$bin\psql.exe" -h localhost -U postgres -d $BaseProd -f (Join-Path $PSScriptRoot 'sql\superstark_resumen_asistencia.sql')
Escribir 'Listo: la asistencia de Superstark volvió a como estaba.' 'Green'
