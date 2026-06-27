using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ApiJBA.DTOs;
using ApiJBA.Entidades;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace ApiJBA.Controllers
{
    /// <summary>
    /// Controlador para el registro y consulta de asistencia laboral del personal.
    /// Registra las marcas de entrada y salida diarias de los empleados autorizados.
    /// </summary>
    [ApiController]
    [Route("api/asistencias")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class AsistenciasController : ControllerBase
    {
        private readonly ApplicationDbContext context;
        private readonly IMapper mapper;

        /// <summary>
        /// Inicializa una nueva instancia de <see cref="AsistenciasController"/>.
        /// </summary>
        public AsistenciasController(ApplicationDbContext context, IMapper mapper)
        {
            this.context = context;
            this.mapper = mapper;
        }

        /// <summary>
        /// Obtiene el historial completo de marcas de asistencia del personal.
        /// </summary>
        /// <returns>Listado de marcas de asistencia.</returns>
        // GET: api/asistencias - Obtener historial de asistencias
        [HttpGet]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult<List<Asistencia>>> Get()
        {
            var asistencias = await context.Asistencias.AsNoTracking().ToListAsync();
            return Ok(asistencias);
        }

        /// <summary>
        /// Registra la marca de entrada de un empleado.
        /// Valida previamente que el personal con la cédula provista exista en el sistema.
        /// </summary>
        /// <param name="dto">DTO conteniendo la marca de asistencia (cédula y fecha/hora de entrada).</param>
        // POST: api/asistencias - Registrar marca de entrada
        [HttpPost]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult> Post(AsistenciaCreacionDto dto)
        {
            // Validar que el personal exista en la base de datos
            var existePersonal = await context.Personal.AnyAsync(x => x.ci_p == dto.ci_p);
            if (!existePersonal)
            {
                return BadRequest($"El personal con la cédula {dto.ci_p} no existe.");
            }

            var asistencia = mapper.Map<Asistencia>(dto);
            context.Asistencias.Add(asistencia);
            await context.SaveChangesAsync();
            return Ok(asistencia);
        }

        /// <summary>
        /// Registra la hora de salida de una asistencia existente.
        /// </summary>
        /// <param name="id">Identificador único del registro de asistencia.</param>
        /// <param name="dto">DTO conteniendo el valor de la fecha/hora de salida.</param>
        // PUT: api/asistencias/{id} - Registrar marca de salida
        [HttpPut("{id}")]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult> Put(int id, AsistenciaCreacionDto dto)
        {
            var asistencia = await context.Asistencias.FindAsync(id);
            if (asistencia == null)
            {
                return NotFound($"No se encontró el registro de asistencia con el ID {id}.");
            }

            // Registrar la salida
            asistencia.salida = dto.salida;
            await context.SaveChangesAsync();
            return Ok(asistencia);
        }
    }
}

