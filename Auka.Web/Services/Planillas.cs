using System.Globalization;
using ClosedXML.Excel;

namespace Auka.Web.Services;

/// <summary>
/// Planillas Excel de verdad (.xlsx) con ClosedXML (licencia MIT, gratis). Leer: primera hoja, primera fila = encabezados.
/// Escribir: encabezado con color, fila fija, filtros y anchos ajustados. Los RUT y códigos se guardan como texto.
/// </summary>
public static class Planillas
{
    public const string TipoXlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private static readonly CultureInfo Cl = CultureInfo.GetCultureInfo("es-CL");

    /// <summary>¿Es un .xlsx? (los .xlsx son un ZIP: empiezan con "PK")</summary>
    public static bool EsExcel(byte[] b) => b.Length > 4 && b[0] == 0x50 && b[1] == 0x4B && b[2] == 0x03 && b[3] == 0x04;

    /// <summary>Lee la primera hoja con datos: encabezados (tal cual vienen) y filas como texto.</summary>
    public static (List<string> Encabezados, List<string[]> Filas) LeerXlsx(byte[] bytes, int maxFilas = 60000)
    {
        using var ms = new MemoryStream(bytes);
        using var libro = new XLWorkbook(ms);
        var hoja = libro.Worksheets.FirstOrDefault(w => w.RangeUsed() != null);
        var enc = new List<string>();
        var filas = new List<string[]>();
        var rango = hoja?.RangeUsed();
        if (hoja == null || rango == null) return (enc, filas);
        var primera = rango.FirstRow().RowNumber();
        var ultimaCol = rango.LastColumn().ColumnNumber();
        var primeraCol = rango.FirstColumn().ColumnNumber();
        for (var c = primeraCol; c <= ultimaCol; c++) enc.Add(Texto(hoja.Cell(primera, c)));
        var ultima = Math.Min(rango.LastRow().RowNumber(), primera + maxFilas);
        for (var r = primera + 1; r <= ultima; r++)
        {
            var fila = new string[enc.Count];
            var vacia = true;
            for (var c = primeraCol; c <= ultimaCol; c++)
            {
                var t = Texto(hoja.Cell(r, c));
                fila[c - primeraCol] = t;
                if (t.Length > 0) vacia = false;
            }
            if (!vacia) filas.Add(fila);
        }
        return (enc, filas);
    }

    /// <summary>Texto de una celda: fechas como dd-MM-aaaa, horas como HH:mm y números sin separador de miles.</summary>
    private static string Texto(IXLCell celda)
    {
        try
        {
            if (celda.IsEmpty()) return "";
            var v = celda.Value;
            if (v.IsDateTime)
            {
                var d = v.GetDateTime();
                return d.Date == new DateTime(1899, 12, 30) || d.Date == new DateTime(1899, 12, 31) ? d.ToString("HH:mm") : d.Hour == 0 && d.Minute == 0 ? d.ToString("dd-MM-yyyy") : d.ToString("dd-MM-yyyy HH:mm");
            }
            if (v.IsTimeSpan) return v.GetTimeSpan().ToString(@"hh\:mm");
            if (v.IsNumber)
            {
                var n = v.GetNumber();
                return n == Math.Floor(n) && Math.Abs(n) < 1e15 ? ((long)n).ToString(CultureInfo.InvariantCulture) : n.ToString("0.##########", Cl);
            }
            if (v.IsBoolean) return v.GetBoolean() ? "Sí" : "No";
            return celda.GetFormattedString().Trim();
        }
        catch { return celda.GetFormattedString().Trim(); }
    }

    public sealed record Hoja(string Nombre, IList<string> Encabezados, IEnumerable<IList<object?>> Filas, IList<string>? Notas = null);

    /// <summary>Arma un .xlsx con una o más hojas. Valores string = texto; números = número; DateTime = fecha.</summary>
    public static byte[] Escribir(params Hoja[] hojas)
    {
        using var libro = new XLWorkbook();
        foreach (var h in hojas)
        {
            var nombre = new string(h.Nombre.Where(ch => !"[]*?/\\:".Contains(ch)).ToArray());
            var ws = libro.Worksheets.Add(nombre.Length > 31 ? nombre[..31] : nombre.Length == 0 ? "Hoja" : nombre);
            for (var c = 0; c < h.Encabezados.Count; c++) ws.Cell(1, c + 1).Value = h.Encabezados[c];
            var r = 2;
            foreach (var fila in h.Filas)
            {
                for (var c = 0; c < fila.Count; c++)
                {
                    var celda = ws.Cell(r, c + 1);
                    switch (fila[c])
                    {
                        case null: break;
                        case decimal d: celda.Value = (double)d; celda.Style.NumberFormat.Format = "0.0"; break;
                        case int i: celda.Value = i; break;
                        case long l: celda.Value = l; break;
                        case double db: celda.Value = db; break;
                        case DateTime dt: celda.Value = dt; celda.Style.DateFormat.Format = "dd-mm-yyyy"; break;
                        default: celda.SetValue(fila[c]!.ToString()); celda.Style.NumberFormat.Format = "@"; break;
                    }
                }
                r++;
            }
            var enc = ws.Range(1, 1, 1, Math.Max(1, h.Encabezados.Count));
            enc.Style.Font.Bold = true;
            enc.Style.Font.FontColor = XLColor.White;
            enc.Style.Fill.BackgroundColor = XLColor.FromHtml("#16325C");
            enc.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            ws.Row(1).Height = 22;
            ws.SheetView.FreezeRows(1);
            if (r > 2) ws.Range(1, 1, r - 1, h.Encabezados.Count).SetAutoFilter();
            ws.Columns(1, h.Encabezados.Count).AdjustToContents(1, Math.Min(r, 300));
            foreach (var col in ws.Columns(1, h.Encabezados.Count)) if (col.Width > 60) col.Width = 60; else if (col.Width < 10) col.Width = 10;
            if (h.Notas is { Count: > 0 })
            {
                var fila = r + 2;
                foreach (var n in h.Notas) { ws.Cell(fila++, 1).Value = n; }
                ws.Range(r + 2, 1, fila - 1, 1).Style.Font.FontColor = XLColor.FromHtml("#5d6f86");
            }
        }
        using var ms = new MemoryStream();
        libro.SaveAs(ms);
        return ms.ToArray();
    }
}
