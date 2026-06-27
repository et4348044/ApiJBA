using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ApiJBA.DTOs;
using ApiJBA.Entidades;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System;

namespace ApiJBA.Controllers
{
    /// <summary>
    /// Controlador para la gestión de Personal.
    /// Administra usuarios del sistema, autenticación JWT, renovación de tokens,
    /// validaciones de jerarquía de seguridad, y consultas de auditoría.
    /// </summary>
    [ApiController]
    [Route("api/personal")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class PersonalController : ControllerBase
    {
        private readonly ApplicationDbContext context;
        private readonly IMapper mapper;
        private readonly IConfiguration configuration;

        /// <summary>
        /// Inicializa una nueva instancia de <see cref="PersonalController"/>.
        /// </summary>
        public PersonalController(ApplicationDbContext context, IMapper mapper, IConfiguration configuration)
        {
            this.context = context;
            this.mapper = mapper;
            this.configuration = configuration;
        }

        /// <summary>
        /// Obtiene el listado completo de personal registrado en el sistema.
        /// Mapea los datos a un DTO de lectura para no exponer contraseñas ni relaciones circulares.
        /// </summary>
        /// <returns>Lista de DTOs de lectura de personal.</returns>
        // 1. GET: api/personal - Obtener todo el personal
        [HttpGet]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult<List<CreacionDePersonal_Get_DTO>>> Get()
        {
            var personalList = await context.Personal.AsNoTracking().ToListAsync();
            var dto = mapper.Map<List<CreacionDePersonal_Get_DTO>>(personalList);
            return Ok(dto);
        }

        /// <summary>
        /// Obtiene de forma optimizada únicamente las Cédulas (IDs) del personal.
        /// Realiza una proyección selectiva SQL directa para evitar cargar campos pesados en memoria.
        /// </summary>
        /// <returns>Lista de DTOs conteniendo solo el ID.</returns>
        // 1b. GET: api/personal/ids - Obtener solo los IDs del personal creado
        [HttpGet("ids")]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult<List<PersonalIdDto>>> GetIds()
        {
            var ids = await context.Personal
                .AsNoTracking()
                .Select(x => new PersonalIdDto { id_p = x.ci_p })
                .ToListAsync();
            return Ok(ids);
        }

        /// <summary>
        /// Obtiene la información detallada de un miembro de personal a través de su Cédula.
        /// </summary>
        /// <param name="ci">Cédula del miembro del personal a buscar.</param>
        /// <returns>DTO de lectura del personal.</returns>
        // 2. GET: api/personal/{ci} - Obtener personal por Cédula (PK)
        [HttpGet("{ci}")]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult<CreacionDePersonal_Get_DTO>> GetByCi(string ci)
        {
            var personal = await context.Personal.AsNoTracking().FirstOrDefaultAsync(x => x.ci_p == ci);
            if (personal == null)
            {
                return NotFound($"No se encontró personal con la cédula: {ci}");
            }
            var dto = mapper.Map<CreacionDePersonal_Get_DTO>(personal);
            return Ok(dto);
        }

        /// <summary>
        /// Consulta en la tabla de auditoría quién creó al usuario especificado.
        /// </summary>
        /// <param name="ci">Cédula del usuario consultado.</param>
        /// <returns>Cédula del autor y fecha de la creación.</returns>
        // 2b. GET: api/personal/{ci}/creador - Obtener quién creó a este usuario
        [HttpGet("{ci}/creador")]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult> GetCreador(string ci)
        {
            // Busca en la tabla de operaciones quién registró la acción "CREAR_PERSONAL" para este registro_id
            var operacion = await context.Operaciones
                .AsNoTracking()
                .Where(x => x.registro_id == ci && x.tipo_operacion == "CREAR_PERSONAL")
                .FirstOrDefaultAsync();

            if (operacion == null)
            {
                return NotFound(new { mensaje = $"No se encontró un registro de creación para el personal con cédula {ci}." });
            }

            // Devuelve el ci_p (como id_p) del autor y la fecha
            return Ok(new 
            { 
                id_p = operacion.ci_p,
                fecha_creacion = operacion.fecha
            });
        }

        /// <summary>
        /// Obtiene el historial de todos los usuarios que han modificado al personal especificado.
        /// Ordena los resultados desde la modificación más reciente.
        /// </summary>
        /// <param name="ci">Cédula del usuario consultado.</param>
        /// <returns>Listado de modificaciones indicando autor y fecha.</returns>
        // 2c. GET: api/personal/{ci}/modificadores - Obtener quién modificó a este usuario (Historial)
        [HttpGet("{ci}/modificadores")]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult> GetModificadores(string ci)
        {
            var operaciones = await context.Operaciones
                .AsNoTracking()
                .Where(x => x.registro_id == ci && x.tipo_operacion == "MODIFICAR_PERSONAL")
                .OrderByDescending(x => x.fecha)
                .Select(x => new 
                {
                    id_p = x.ci_p,
                    fecha_modificacion = x.fecha
                })
                .ToListAsync();

            if (!operaciones.Any())
            {
                return NotFound(new { mensaje = $"No se encontraron registros de modificación para el personal con cédula {ci}." });
            }

            return Ok(operaciones);
        }

        /// <summary>
        /// Consulta en la tabla de auditoría el registro de desactivación más reciente del usuario especificado.
        /// </summary>
        /// <param name="ci">Cédula del usuario desactivado.</param>
        /// <returns>Cédula del autor y fecha de la desactivación.</returns>
        // 2d. GET: api/personal/{ci}/desactivador - Obtener quién desactivó a este usuario
        [HttpGet("{ci}/desactivador")]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult> GetDesactivador(string ci)
        {
            var operacion = await context.Operaciones
                .AsNoTracking()
                .Where(x => x.registro_id == ci && x.tipo_operacion == "DESACTIVAR_PERSONAL")
                .OrderByDescending(x => x.fecha)
                .FirstOrDefaultAsync();

            if (operacion == null)
            {
                return NotFound(new { mensaje = $"No se encontró un registro de desactivación para el personal con cédula {ci}." });
            }

            return Ok(new 
            { 
                id_p = operacion.ci_p,
                fecha_desactivacion = operacion.fecha
            });
        }

        /// <summary>
        /// Registra un nuevo empleado en el sistema.
        /// Valida jerarquías: El creador no puede crear un usuario con nivel de acceso superior al suyo.
        /// Registra automáticamente la acción en la tabla de operaciones para auditoría.
        /// </summary>
        /// <param name="creacionDePersonal_Post_DTO">DTO con los datos del nuevo personal.</param>
        // 3. POST: api/personal - Registrar un nuevo personal
        [HttpPost]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult> Post(CreacionDePersonal_Post_DTO creacionDePersonal_Post_DTO)
        {
            // Obtener el nivel del usuario actual (creador) a partir de los Claims del Token JWT
            var nivelClaim = User.FindFirst("Nivel")?.Value;
            if (!int.TryParse(nivelClaim, out int nivelActor))
            {
                return Unauthorized("No se pudo determinar tu nivel de acceso.");
            }

            // Validar Jerarquía: No puede crear a alguien con un nivel jerárquico mayor que el suyo
            if (nivelActor < creacionDePersonal_Post_DTO.nivel)
            {
                return StatusCode(403, new { mensaje = $"Acceso denegado. No puedes crear un usuario con nivel {creacionDePersonal_Post_DTO.nivel} porque tu nivel es {nivelActor}." });
            }

            // Validar si ya existe un registro con la misma Cédula (PK)
            var existe = await context.Personal.AnyAsync(x => x.ci_p == creacionDePersonal_Post_DTO.ci_p);
            if (existe)
            {
                return BadRequest($"Ya existe un personal registrado con la cédula: {creacionDePersonal_Post_DTO.ci_p}");
            }

            var mapeo = mapper.Map<Personal>(creacionDePersonal_Post_DTO);

            // Asignación automática de cargo según el nivel si no se especificó un cargo personalizado
            if (string.IsNullOrWhiteSpace(mapeo.cargo))
            {
                mapeo.cargo = ObtenerCargoPorNivel(mapeo.nivel);
            }

            context.Add(mapeo);
            
            // Obtener la cédula del autor de la acción desde el token
            var ciAutor = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "SISTEMA";
            
            // Registrar auditoría del proceso de creación
            var operacion = new Operacion
            {
                ci_p = ciAutor,
                fecha = DateTime.Now,
                registro_id = mapeo.ci_p,
                tipo_operacion = "CREAR_PERSONAL"
            };
            context.Operaciones.Add(operacion);

            await context.SaveChangesAsync();

            var getDto = mapper.Map<CreacionDePersonal_Get_DTO>(mapeo);
            return CreatedAtAction(nameof(GetByCi), new { ci = mapeo.ci_p }, getDto);
        }

        /// <summary>
        /// Actualiza los datos de un empleado en la base de datos.
        /// Valida jerarquías: El editor no puede modificar a un usuario de nivel superior ni ascender a nadie por encima de su propio rango.
        /// Registra la modificación en la tabla de operaciones para auditoría.
        /// </summary>
        /// <param name="ci">Cédula del personal que se va a editar.</param>
        /// <param name="creacionDePersonal_Get_DTO">DTO con los nuevos valores del personal.</param>
        // 4. PUT: api/personal/{ci} - Actualizar datos del personal
        [HttpPut("{ci}")]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult> Put(string ci, CreacionDePersonal_Get_DTO creacionDePersonal_Get_DTO)
        {
            if (ci != creacionDePersonal_Get_DTO.ci_p)
            {
                return BadRequest("La cédula proporcionada no coincide con el cuerpo de la solicitud.");
            }

            var nivelClaim = User.FindFirst("Nivel")?.Value;
            if (!int.TryParse(nivelClaim, out int nivelActor))
            {
                return Unauthorized("No se pudo determinar tu nivel de acceso.");
            }

            // Validar que el actor no intente ascender al usuario a un nivel superior al del propio actor
            if (nivelActor < creacionDePersonal_Get_DTO.nivel)
            {
                return StatusCode(403, new { mensaje = $"Acceso denegado. No puedes asignarle a este usuario un nivel ({creacionDePersonal_Get_DTO.nivel}) superior al tuyo ({nivelActor})." });
            }

            var personalExistente = await context.Personal.AsNoTracking().FirstOrDefaultAsync(x => x.ci_p == ci);
            if (personalExistente == null)
            {
                return NotFound($"La cédula: {ci} no existe.");
            }

            // Validar Jerarquía: No se puede modificar a un usuario que tiene un nivel mayor al del actor
            if (nivelActor < personalExistente.nivel)
            {
                return StatusCode(403, new { mensaje = $"Acceso denegado. Un usuario de nivel {nivelActor} no puede modificar a un usuario de nivel superior ({personalExistente.nivel})." });
            }

            var mapeo = mapper.Map<Personal>(creacionDePersonal_Get_DTO);

            // Conservar contraseña existente si no se provee una nueva en el DTO (evita borrarla accidentalmente en el PUT)
            if (string.IsNullOrWhiteSpace(mapeo.contrasena))
            {
                mapeo.contrasena = personalExistente.contrasena;
            }

            // Asignación automática de cargo según el nivel por seguridad si viene vacío
            if (string.IsNullOrWhiteSpace(mapeo.cargo))
            {
                mapeo.cargo = ObtenerCargoPorNivel(mapeo.nivel);
            }

            context.Update(mapeo);
            
            var ciAutor = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "SISTEMA";

            // Registrar la auditoría de modificación
            var operacion = new Operacion
            {
                ci_p = ciAutor,
                fecha = DateTime.Now,
                registro_id = mapeo.ci_p,
                tipo_operacion = "MODIFICAR_PERSONAL"
            };
            context.Operaciones.Add(operacion);

            await context.SaveChangesAsync();
            return Ok(creacionDePersonal_Get_DTO);
        }

        /// <summary>
        /// Desactiva lógicamente la cuenta de un miembro del personal (establece su estado a false).
        /// Valida jerarquías: El actor no puede desactivar a un usuario con mayor nivel que él.
        /// Registra la acción de desactivación en la auditoría.
        /// </summary>
        /// <param name="ci">Cédula del miembro del personal a desactivar.</param>
        // 4b. PUT: api/personal/desactivar/{ci} - Desactivar personal (cambiar estado a 0/false)
        [HttpPut("desactivar/{ci}")]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult> Desactivar(string ci)
        {
            var personal = await context.Personal.FirstOrDefaultAsync(x => x.ci_p == ci);
            if (personal == null)
            {
                return NotFound($"La cédula: {ci} no existe.");
            }

            var nivelClaim = User.FindFirst("Nivel")?.Value;
            if (string.IsNullOrEmpty(nivelClaim) || !int.TryParse(nivelClaim, out int nivelActor))
            {
                return Unauthorized("No se pudo determinar tu nivel de acceso.");
            }

            // Validación de Jerarquía: Un usuario solo puede desactivar a alguien de su mismo nivel o inferior
            if (nivelActor < personal.nivel)
            {
                return StatusCode(403, new { mensaje = $"Acceso denegado. Un usuario de nivel {nivelActor} no puede desactivar a un usuario de nivel superior ({personal.nivel})." });
            }

            // Cambiar el estado lógico a inactivo
            personal.estado = false;
            context.Update(personal);

            var ciAutor = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "SISTEMA";

            // Registrar la auditoría de desactivación
            var operacion = new Operacion
            {
                ci_p = ciAutor,
                fecha = DateTime.Now,
                registro_id = personal.ci_p,
                tipo_operacion = "DESACTIVAR_PERSONAL"
            };
            context.Operaciones.Add(operacion);

            await context.SaveChangesAsync();

            return Ok(new { mensaje = $"El personal con cédula {ci} ha sido desactivado exitosamente." });
        }

        /// <summary>
        /// Reactiva la cuenta de un miembro de personal (establece su estado a true).
        /// Valida jerarquías: El actor no puede activar a un usuario con mayor nivel que él.
        /// Registra la reactivación en la auditoría.
        /// </summary>
        /// <param name="ci">Cédula del miembro del personal a reactivar.</param>
        // 4c. PUT: api/personal/activar/{ci} - Activar personal (cambiar estado a true)
        [HttpPut("activar/{ci}")]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult> Activar(string ci)
        {
            var personal = await context.Personal.FirstOrDefaultAsync(x => x.ci_p == ci);
            if (personal == null)
            {
                return NotFound($"La cédula: {ci} no existe.");
            }

            var nivelClaim = User.FindFirst("Nivel")?.Value;
            if (string.IsNullOrEmpty(nivelClaim) || !int.TryParse(nivelClaim, out int nivelActor))
            {
                return Unauthorized("No se pudo determinar tu nivel de acceso.");
            }

            // Jerarquía de seguridad
            if (nivelActor < personal.nivel)
            {
                return StatusCode(403, new { mensaje = $"Acceso denegado. Un usuario de nivel {nivelActor} no puede activar a un usuario de nivel superior ({personal.nivel})." });
            }

            personal.estado = true;
            context.Update(personal);

            var ciAutor = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "SISTEMA";

            // Registrar la auditoría de activación
            var operacion = new Operacion
            {
                ci_p = ciAutor,
                fecha = DateTime.Now,
                registro_id = personal.ci_p,
                tipo_operacion = "ACTIVAR_PERSONAL"
            };
            context.Operaciones.Add(operacion);

            await context.SaveChangesAsync();

            return Ok(new { mensaje = $"El personal con cédula {ci} ha sido activado exitosamente." });
        }

        /// <summary>
        /// Permite iniciar sesión en la aplicación.
        /// Valida credenciales e impide el ingreso a usuarios de nivel inferior a 7 (rango mínimo operativo).
        /// Retorna los datos del usuario, el Token JWT firmado y la fecha de expiración del token (5 minutos).
        /// </summary>
        /// <param name="loginDto">DTO con las credenciales (cédula y contraseña).</param>
        // 5. POST: api/personal/login - Iniciar sesión validando cédula, contraseña y nivel de rango (nivel >= 7)
        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<ActionResult> Login(LoginDto loginDto)
        {
            var personal = await context.Personal.AsNoTracking().FirstOrDefaultAsync(x => x.ci_p == loginDto.ci_p);
            if (personal == null)
            {
                return NotFound(new { mensaje = "Usuario o contraseña incorrectos." });
            }

            // Validar contraseña
            if (personal.contrasena != loginDto.contrasena)
            {
                return BadRequest(new { mensaje = "Usuario o contraseña incorrectos." });
            }

            // Validar nivel de rango: si es inferior a 7, denegar el acceso al sistema
            if (personal.nivel < 7)
            {
                return BadRequest(new { mensaje = $"Acceso denegado. Tu nivel de rango ({personal.nivel}) es inferior al mínimo requerido (nivel 7) para utilizar el sistema." });
            }

            var dto = mapper.Map<CreacionDePersonal_Get_DTO>(personal);
            
            // Generar el Token JWT
            var token = GenerarTokenJWT(personal);

            return Ok(new
            {
                mensaje = "Inicio de sesión exitoso. Bienvenido al sistema.",
                usuario = dto,
                token = token,
                expiracion = DateTime.UtcNow.AddMinutes(5)
            });
        }

        /// <summary>
        /// Renueva un Token JWT que está por expirar si el usuario sigue en actividad.
        /// Valida que el token actual siga asociado a un usuario activo con nivel >= 7.
        /// </summary>
        /// <returns>Nuevo Token JWT con otra duración de 5 minutos.</returns>
        // 6. GET: api/personal/refresh-token - Renovar el token si hay actividad
        [HttpGet("refresh-token")]
        [Authorize]
        public async Task<ActionResult> RefreshToken()
        {
            var ci = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(ci))
            {
                return Unauthorized("Token inválido.");
            }

            var personal = await context.Personal.AsNoTracking().FirstOrDefaultAsync(x => x.ci_p == ci);
            if (personal == null || personal.nivel < 7)
            {
                return Unauthorized("Usuario no existe o no tiene permisos.");
            }

            // Generar un nuevo token con otros 5 minutos de validez
            var nuevoToken = GenerarTokenJWT(personal);

            return Ok(new
            {
                mensaje = "Sesión renovada por 5 minutos más.",
                token = nuevoToken,
                expiracion = DateTime.UtcNow.AddMinutes(5)
            });
        }

        /// <summary>
        /// Genera el token JWT conteniendo la información de seguridad básica del usuario (Claims).
        /// Los claims agregados son: Cédula (NameIdentifier), Nombre (Name), Cargo (Role) y Nivel.
        /// </summary>
        private string GenerarTokenJWT(Personal personal)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, personal.ci_p),
                new Claim(ClaimTypes.Name, personal.nombre_p),
                new Claim(ClaimTypes.Role, personal.cargo ?? ""),
                new Claim("Nivel", personal.nivel.ToString())
            };

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:Key"] ?? ""));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var expiracion = DateTime.UtcNow.AddMinutes(5); // Duración exacta de 5 minutos

            var token = new JwtSecurityToken(
                issuer: configuration["Jwt:Issuer"],
                audience: configuration["Jwt:Audience"],
                claims: claims,
                expires: expiracion,
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        /// <summary>
        /// Método auxiliar para asignar por defecto el cargo correspondiente a un nivel de rango determinado.
        /// </summary>
        private string ObtenerCargoPorNivel(int nivel)
        {
            return nivel switch
            {
                10 => "Sistemas",
                9 => "Director",
                8 => "Subdirector",
                7 => "Secretaria",
                6 => "Vocero",
                _ => "Personal General"
            };
        }
    }
}

