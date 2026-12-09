-- AUKA · Deshacer el arreglo de asistencia de Superstark: deja cada registro como estaba antes (desde el respaldo).
-- Solo toca los registros que están en el respaldo (Superstark). No borra el respaldo.
BEGIN;
UPDATE "Asistencias" a
   SET "Estado" = b."Estado", "Presente" = b."Presente", "HoraLlegada" = b."HoraLlegada", "Observacion" = b."Observacion"
  FROM "Asistencias_respaldo_superstark" b
 WHERE a."Id" = b."Id";
COMMIT;
