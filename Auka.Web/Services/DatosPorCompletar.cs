using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Services;

/// <summary>
/// ⚠️ Datos por completar (acordado con Andrés el 3-dic): AUKA no deja campos importantes vacíos.
///  - Alumno/a: fecha de nacimiento y al menos un apoderado/a (RUT, nombres, apellidos y curso ya vienen siempre).
///  - Apoderado/a: un teléfono o un correo real.
///  - Personal: su RUT, correo institucional (es su usuario) y cargo (su rol) siempre existen, así que no aparece aquí.
/// Se calcula en vivo: cada fila desaparece sola cuando se completa. No hay opción de omitir.
/// </summary>
public static class DatosPorCompletar
{
    public sealed record Fila(string Tipo, int Id, string Persona, string Rut, string Detalle, string Falta, int? EstudianteId = null);

    public static async Task<int> ContarAsync(ApplicationDbContext db, int anio)
    {
        var l = await ListarAsync(db, anio, soloContar: true);
        return l.Count;
    }

    public static async Task<List<Fila>> ListarAsync(ApplicationDbContext db, int anio, bool soloContar = false)
    {
        var r = new List<Fila>();
        var alumnos = await db.Estudiantes.AsNoTracking()
            .Where(e => e.FechaBaja == null && e.Usuario != null && e.Usuario.Activo && e.Curso != null && e.Curso.AnioAcademico == anio && e.Curso.Nombre != "Pacientes"
                && (e.FechaNacimiento == null || !e.Apoderados.Any()))
            .Select(e => new { e.Id, N = e.Usuario!.Apellido + ", " + e.Usuario.Nombre, e.Usuario.Rut, C = e.Curso!.Nombre + " " + e.Curso.Letra, Nac = e.FechaNacimiento == null, SinApo = !e.Apoderados.Any() })
            .Take(500).ToListAsync();
        foreach (var a in alumnos.OrderBy(a => a.C).ThenBy(a => a.N))
        {
            if (a.SinApo) r.Add(new Fila("apoderado", a.Id, a.N, a.Rut, a.C.Trim(), "Apoderado/a"));
            if (a.Nac) r.Add(new Fila("nacimiento", a.Id, a.N, a.Rut, a.C.Trim(), "Fecha de nacimiento"));
        }
        var apos = await db.Apoderados.AsNoTracking()
            .Where(a => a.Usuario != null && a.Usuario.Activo && (a.TelefonoContacto == null || a.TelefonoContacto == "") && (a.Usuario.Telefono == null || a.Usuario.Telefono == "")
                && a.Usuario.Email.EndsWith("auka.cl") && (a.Usuario.EmailPersonal == null || a.Usuario.EmailPersonal == "")
                && a.Estudiantes.Any(v => v.Estudiante != null && v.Estudiante.FechaBaja == null && v.Estudiante.Curso != null && v.Estudiante.Curso.AnioAcademico == anio))
            .Select(a => new { a.Id, N = a.Usuario!.Apellido + ", " + a.Usuario.Nombre, a.Usuario.Rut, Hijos = a.Estudiantes.Select(v => v.Estudiante!.Usuario!.Nombre).ToList() })
            .Take(500).ToListAsync();
        foreach (var a in apos.OrderBy(a => a.N)) r.Add(new Fila("contacto", a.Id, a.N, a.Rut, "Apoderado/a de " + string.Join(", ", a.Hijos), "Teléfono o correo"));
        return r;
    }
}
