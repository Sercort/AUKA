-- AUKA · Resumen de asistencia de Superstark (básica y media): solo lee, no cambia nada.
-- Si hay más de un colegio Superstark, usa el que tiene alumnos/as en 2026.
WITH col AS (
    SELECT k."Id" FROM "Colegios" k
      JOIN "Cursos" c ON c."ColegioId" = k."Id" AND c."AnioAcademico" = 2026
      JOIN "Estudiantes" e ON e."CursoId" = c."Id"
     WHERE replace(lower(k."Nombre"), ' ', '') LIKE '%superstark%'
     GROUP BY k."Id" ORDER BY count(*) DESC LIMIT 1)
SELECT CASE WHEN pct < 85 THEN '1. Bajo 85%' WHEN pct < 90 THEN '2. Entre 85% y 90%' ELSE '3. Sobre 90%' END AS asistencia, count(*) AS alumnos
FROM (SELECT x."EstudianteId", 100.0 * count(*) FILTER (WHERE x.esta) / count(*) AS pct
      FROM (SELECT a."EstudianteId", (a."Fecha" AT TIME ZONE 'UTC')::date d, bool_or(a."Estado" IN (0, 2)) esta
            FROM "Asistencias" a GROUP BY 1, 2) x
      JOIN "Estudiantes" e ON e."Id" = x."EstudianteId"
      JOIN "Cursos" c ON c."Id" = e."CursoId"
      WHERE c."ColegioId" = (SELECT "Id" FROM col) AND c."Nombre" NOT ILIKE '%nder%'
      GROUP BY 1) z
GROUP BY 1 ORDER BY 1;
