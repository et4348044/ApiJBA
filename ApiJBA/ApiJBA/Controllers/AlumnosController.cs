using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ApiJBA.DTOs;
using ApiJBA.Entidades;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System;

namespace ApiJBA.Controllers
{
    /// <summary>
    /// Controlador para la administración de Alumnos.
    /// Gestiona los expedientes de los niños inscritos y el proceso escolar
    /// anual de promoción de salas y graduación de egresados.
    /// </summary>
    [ApiController]
    [Route("api/alumnos")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class AlumnosController : ControllerBase
    {
        private readonly ApplicationDbContext context;
        private readonly IMapper mapper;

        /// <summary>
        /// Inicializa una nueva instancia de <see cref="AlumnosController"/>.
        /// </summary>
        public AlumnosController(ApplicationDbContext context, IMapper mapper)
        {
            this.context = context;
            this.mapper = mapper;
        }

        /// <summary>
        /// Obtiene el listado completo de los alumnos registrados en el preescolar.
        /// </summary>
        /// <returns>Lista completa de alumnos.</returns>
        // GET: api/alumnos - Obtener todos los alumnos
        [HttpGet]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult<List<Alumno>>> Get()
        {
            var alumnos = await context.Alumnos.AsNoTracking().ToListAsync();
            return Ok(alumnos);
        }

        /// <summary>
        /// Registra un nuevo alumno en la base de datos.
        /// Valida que la cédula escolar/identidad del alumno no esté duplicada.
        /// </summary>
        /// <param name="dto">DTO conteniendo la información del alumno a crear.</param>
        // POST: api/alumnos - Registrar un nuevo alumno
        [HttpPost]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult> Post(AlumnoCreacionDto dto)
        {
            // Validar si ya existe el alumno con la misma cédula
            var existe = await context.Alumnos.AnyAsync(x => x.ci_alumno == dto.ci_alumno);
            if (existe)
            {
                return BadRequest($"Ya existe un alumno registrado con la cédula: {dto.ci_alumno}");
            }

            var alumno = mapper.Map<Alumno>(dto);
            context.Alumnos.Add(alumno);
            await context.SaveChangesAsync();
            return Ok(alumno);
        }

        /// <summary>
        /// Elimina físicamente el expediente de un alumno de la base de datos.
        /// </summary>
        /// <param name="ci">Cédula del alumno a eliminar.</param>
        // DELETE: api/alumnos/{ci} - Eliminar un alumno
        [HttpDelete("{ci}")]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult> Delete(string ci)
        {
            var alumno = await context.Alumnos.FindAsync(ci);
            if (alumno == null)
            {
                return NotFound($"El alumno con cédula {ci} no existe.");
            }
            context.Alumnos.Remove(alumno);
            await context.SaveChangesAsync();
            return Ok(new { mensaje = $"Alumno con cédula {ci} eliminado exitosamente." });
        }

        /// <summary>
        /// Actualiza la información de un alumno.
        /// </summary>
        /// <param name="ci">Cédula del alumno a modificar.</param>
        /// <param name="dto">DTO con la información actualizada.</param>
        // PUT: api/alumnos/{ci} - Actualizar datos de un alumno
        [HttpPut("{ci}")]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult> Put(string ci, AlumnoCreacionDto dto)
        {
            var alumno = await context.Alumnos.FindAsync(ci);
            if (alumno == null)
            {
                return NotFound($"El alumno con cédula {ci} no existe.");
            }

            // Actualizar campos correspondientes
            alumno.nombre_alumno = dto.nombre_alumno;
            alumno.estado_alumno = dto.estado_alumno;
            alumno.motivo_a = dto.motivo_a;
            alumno.edad_alumno = dto.edad_alumno;
            alumno.sexo = dto.sexo;
            alumno.cardiovascular = dto.cardiovascular;
            alumno.partida_nacimiento = dto.partida_nacimiento;
            alumno.ci_representante = dto.ci_representante;

            await context.SaveChangesAsync();
            return Ok(alumno);
        }

        /// <summary>
        /// Ejecuta el proceso de fin de año escolar y promoción de alumnos.
        /// Lógica del proceso:
        /// 1. Busca las inscripciones y salones activos.
        /// 2. Para cada alumno inscrito, si el salón corresponde a "Sala de 5 Años" (último nivel de preescolar),
        ///    el alumno se gradúa: se cambia su estado a inactivo (0), se le asigna el motivo de "Graduado / Egresado"
        ///    y se remueve de las inscripciones activas.
        /// 3. Si el alumno está en niveles inferiores (Sala 3 o Sala 4), es promovido de grado (ej. de Sala 3 a Sala 4).
        ///    Se incrementa su edad en 1 año, se actualiza el motivo de promoción y se le inscribe en la siguiente sección.
        /// </summary>
        // POST: api/alumnos/promocionar - Proceso Escolar Automático de Promoción
        [HttpPost("promocionar")]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult> Promocionar()
        {
            try
            {
                var inscripciones = await context.Inscripciones.ToListAsync();
                var matriculas = await context.Matriculas.ToListAsync();
                var alumnos = await context.Alumnos.ToListAsync();

                foreach (var insc in inscripciones)
                {
                    var matriculaActual = matriculas.Find(m => m.id_aula == insc.id_aula);
                    if (matriculaActual == null) continue;

                    var alumno = alumnos.Find(a => a.ci_alumno == insc.ci_alumno);
                    if (alumno == null) continue;

                    // Si es Sala de 5 Años, se gradúa (egresa) y se le da de baja en inscripciones activas
                    if (matriculaActual.aula.Contains("5"))
                    {
                        alumno.estado_alumno = 0; // Inactivo / Graduado en el sistema escolar
                        alumno.motivo_a = "Graduado / Egresado";
                        alumno.fecha_salida_a = DateTime.Now;
                        
                        context.Inscripciones.Remove(insc);
                    }
                    else
                    {
                        // Determinar la siguiente aula (Sala 3 -> Sala 4 -> Sala 5)
                        string siguienteAulaNum = matriculaActual.aula.Contains("3") ? "4" : "5";
                        
                        // Intentar buscar la misma sección (ej: "A") y turno en el siguiente nivel
                        var siguienteMatricula = matriculas.Find(m => 
                            m.aula.Contains(siguienteAulaNum) && 
                            m.seccion.ToLower().Trim() == matriculaActual.seccion.ToLower().Trim()
                        );

                        // Si no encuentra la misma sección, busca cualquier sección disponible del siguiente nivel
                        if (siguienteMatricula == null)
                        {
                            siguienteMatricula = matriculas.Find(m => m.aula.Contains(siguienteAulaNum));
                        }

                        if (siguienteMatricula != null)
                        {
                            // Promover la inscripción del alumno al nuevo salón
                            insc.id_aula = siguienteMatricula.id_aula;
                            alumno.edad_alumno += 1;
                            alumno.motivo_a = $"Promovido de Sala { (siguienteAulaNum == "4" ? "3" : "4") } a Sala {siguienteAulaNum}";
                        }
                    }
                }

                await context.SaveChangesAsync();
                return Ok(new { mensaje = "Promoción de año escolar ejecutada con éxito." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { title = "Error Interno", mensaje = ex.Message, stack = ex.StackTrace });
            }
        }
    }
}

