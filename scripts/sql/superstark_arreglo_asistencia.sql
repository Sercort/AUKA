-- =====================================================================================
-- AUKA · Arreglo de asistencia SOLO para el Colegio Superstark (datos de prueba)
-- Qué hace: cambia algunos días de "Presente" a "Ausente" o "Justificado" en básica y media,
--           para que el año se parezca a un colegio real:
--             · 7 alumnos/as quedan bajo 85% (repiten por asistencia si no se autoriza)
--             · 13 quedan entre 85% y 89% (en riesgo)
--             · el resto, con faltas normales (91% a 97%)
-- Qué NO hace: no borra nada, no toca prekínder ni kínder, no toca otro colegio
--              (Madre del Rosario queda igual), no agrega ni quita alumnos.
-- Seguridad:
--   1) Si no encuentra exactamente UN colegio llamado Superstark, se detiene sin cambiar nada.
--   2) Antes de cambiar, copia la asistencia de Superstark a la tabla nueva
--      "Asistencias_respaldo_superstark" (para volver atrás con el otro archivo).
--   3) Si ese respaldo ya existe (el arreglo ya se aplicó), se detiene sin cambiar nada.
--   4) Todo va en una transacción: si algo falla, no queda nada a medias.
-- Cómo correrlo: NO directo. Usa scripts\superstark-arreglo-asistencia.ps1 (respalda AukaProd y luego lo ejecuta),
--   en el horario de mantención (22:00 a 03:00).
-- =====================================================================================
BEGIN;
DO $$
DECLARE
    col int; n int; r record; dias date[]; total int; meta numeric; faltan int;
    s int; largo int; i int; vueltas int; justif boolean; cambiados int := 0;
BEGIN
    -- Puede haber más de un colegio con ese nombre (por ejemplo, uno de prueba dado de baja):
    -- se usa el que tiene alumnos/as este año; si hay empate o ninguno tiene alumnos/as, no se hace nada.
    SELECT count(*) INTO n FROM "Colegios" WHERE replace(lower("Nombre"), ' ', '') LIKE '%superstark%';
    IF n = 0 THEN
        RAISE EXCEPTION 'No hay ningún colegio Superstark. Colegios en esta base: %. No se cambió nada.',
            (SELECT string_agg('"' || "Nombre" || '"', ', ') FROM "Colegios");
    END IF;
    SELECT k."Id" INTO col
      FROM "Colegios" k
      JOIN "Cursos" c ON c."ColegioId" = k."Id" AND c."AnioAcademico" = 2026
      JOIN "Estudiantes" e ON e."CursoId" = c."Id"
     WHERE replace(lower(k."Nombre"), ' ', '') LIKE '%superstark%'
     GROUP BY k."Id"
     ORDER BY count(*) DESC
     LIMIT 1;
    IF col IS NULL THEN
        RAISE EXCEPTION 'Ningún colegio Superstark tiene alumnos/as en 2026. No se cambió nada.';
    END IF;
    IF (SELECT count(*) FROM (
            SELECT k."Id", count(*) AS n FROM "Colegios" k
              JOIN "Cursos" c ON c."ColegioId" = k."Id" AND c."AnioAcademico" = 2026
              JOIN "Estudiantes" e ON e."CursoId" = c."Id"
             WHERE replace(lower(k."Nombre"), ' ', '') LIKE '%superstark%'
             GROUP BY k."Id") z
         WHERE z.n = (SELECT count(*) FROM "Cursos" c JOIN "Estudiantes" e ON e."CursoId" = c."Id" WHERE c."ColegioId" = col AND c."AnioAcademico" = 2026)) > 1 THEN
        RAISE EXCEPTION 'Hay dos colegios Superstark con la misma cantidad de alumnos/as: no sé cuál es. No se cambió nada.';
    END IF;
    RAISE NOTICE 'Colegio Superstark elegido: Id % (el que tiene alumnos/as en 2026).', col;

    IF to_regclass('public."Asistencias_respaldo_superstark"') IS NOT NULL THEN
        RAISE EXCEPTION 'El respaldo "Asistencias_respaldo_superstark" ya existe: este arreglo ya se aplicó. No se cambió nada.';
    END IF;
    EXECUTE format('CREATE TABLE "Asistencias_respaldo_superstark" AS
                    SELECT a.* FROM "Asistencias" a JOIN "Cursos" c ON c."Id" = a."CursoId" WHERE c."ColegioId" = %s', col);

    PERFORM setseed(0.2026);   -- siempre el mismo resultado
    FOR r IN
        SELECT e."Id" AS est, row_number() OVER (ORDER BY random()) AS k
        FROM "Estudiantes" e JOIN "Cursos" c ON c."Id" = e."CursoId"
        WHERE c."ColegioId" = col AND c."AnioAcademico" = 2026
          AND c."Nombre" NOT ILIKE '%kinder%' AND c."Nombre" NOT ILIKE '%kínder%'
    LOOP
        meta := CASE WHEN r.k <= 7  THEN 0.75 + random() * 0.08     -- bajo 85%
                     WHEN r.k <= 20 THEN 0.86 + random() * 0.03     -- en riesgo (85% a 89%)
                     ELSE 0.91 + random() * 0.06 END;               -- normal
        SELECT array_agg(d ORDER BY d) INTO dias
        FROM (SELECT DISTINCT (a."Fecha" AT TIME ZONE 'UTC')::date AS d FROM "Asistencias" a WHERE a."EstudianteId" = r.est) x;
        total := coalesce(array_length(dias, 1), 0);
        CONTINUE WHEN total = 0;
        -- días sin estar en clases (ausente o justificado) que ya tiene
        SELECT total - count(*) INTO n FROM (
            SELECT (a."Fecha" AT TIME ZONE 'UTC')::date FROM "Asistencias" a
            WHERE a."EstudianteId" = r.est GROUP BY 1 HAVING bool_or(a."Estado" IN (0, 2))) p;
        faltan := round(total * (1 - meta)) - n;
        vueltas := 0;
        WHILE faltan > 0 AND vueltas < 3000 LOOP
            vueltas := vueltas + 1;
            s := 1 + floor(random() * total)::int;
            largo := least(faltan, 1 + floor(random() * 4)::int);   -- faltas seguidas de 1 a 4 días (un resfrío)
            justif := random() < 0.3;
            FOR i IN s .. least(s + largo - 1, total) LOOP
                UPDATE "Asistencias"
                   SET "Estado" = CASE WHEN justif THEN 3 ELSE 1 END, "Presente" = false, "HoraLlegada" = NULL,
                       "Observacion" = CASE WHEN justif THEN 'Certificado médico' ELSE NULL END
                 WHERE "EstudianteId" = r.est AND ("Fecha" AT TIME ZONE 'UTC')::date = dias[i] AND "Estado" IN (0, 2);
                IF FOUND THEN faltan := faltan - 1; cambiados := cambiados + 1; END IF;
            END LOOP;
        END LOOP;
    END LOOP;
    RAISE NOTICE 'Listo: % días-alumno cambiados a ausente o justificado en Superstark.', cambiados;
END $$;
COMMIT;

-- Para revisar el resultado (opcional): % de asistencia por alumno/a, de menor a mayor
-- SELECT e."Id", u."Nombre", u."Apellido", c."Nombre" || ' ' || c."Letra" AS curso,
--        round(100.0 * count(*) FILTER (WHERE x.esta) / count(*), 1) AS pct
-- FROM (SELECT a."EstudianteId", (a."Fecha" AT TIME ZONE 'UTC')::date d, bool_or(a."Estado" IN (0,2)) esta
--       FROM "Asistencias" a GROUP BY 1, 2) x
-- JOIN "Estudiantes" e ON e."Id" = x."EstudianteId" JOIN "Usuarios" u ON u."Id" = e."UsuarioId" JOIN "Cursos" c ON c."Id" = e."CursoId"
-- JOIN "Colegios" k ON k."Id" = c."ColegioId" WHERE replace(lower(k."Nombre"), ' ', '') LIKE '%superstark%'
-- GROUP BY 1, 2, 3, 4 ORDER BY pct LIMIT 30;
