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
    /// Controlador para la gestión de Traslados de mercancía e insumos entre depósitos y aulas.
    /// Realiza validaciones transaccionales de existencias (stock) y auditoría de movimientos.
    /// </summary>
    [ApiController]
    [Route("api/traslados")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class TrasladosController : ControllerBase
    {
        private readonly ApplicationDbContext context;
        private readonly IMapper mapper;

        /// <summary>
        /// Inicializa una nueva instancia de <see cref="TrasladosController"/>.
        /// </summary>
        public TrasladosController(ApplicationDbContext context, IMapper mapper)
        {
            this.context = context;
            this.mapper = mapper;
        }

        /// <summary>
        /// Obtiene el listado histórico de traslados de mercancía registrados en el sistema.
        /// </summary>
        /// <returns>Lista de traslados.</returns>
        // GET: api/traslados - Obtener historial de traslados
        [HttpGet]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult<List<Traslado>>> Get()
        {
            var traslados = await context.Traslados.AsNoTracking().ToListAsync();
            return Ok(traslados);
        }

        /// <summary>
        /// Registra un nuevo traslado de mercancía.
        /// Lógica del proceso:
        /// 1. Valida que existan el depósito de origen, el depósito de destino, el producto y el personal responsable.
        /// 2. Consulta el stock del producto en el depósito origen. Si no hay suficiente cantidad, retorna BadRequest.
        /// 3. Descuenta la cantidad del stock del depósito de origen.
        /// 4. Incrementa el stock en el depósito de destino (o crea el registro de stock si no existía previamente).
        /// 5. Guarda el historial del traslado y aplica los cambios de forma transaccional.
        /// </summary>
        /// <param name="dto">DTO conteniendo la información del traslado a realizar.</param>
        // POST: api/traslados - Registrar un nuevo traslado de stock
        [HttpPost]
        [Authorize(Policy = "NivelOperativo")]
        public async Task<ActionResult> Post(TrasladoCreacionDto dto)
        {
            // Validar dependencias (claves foráneas) antes de realizar operaciones de stock
            var existeOrigen = await context.Depositos.AnyAsync(x => x.id_deposito == dto.id_dep_origen);
            if (!existeOrigen)
            {
                return BadRequest($"El depósito de origen con ID {dto.id_dep_origen} no existe.");
            }

            var existeDestino = await context.Depositos.AnyAsync(x => x.id_deposito == dto.id_dep_destino);
            if (!existeDestino)
            {
                return BadRequest($"El depósito de destino con ID {dto.id_dep_destino} no existe.");
            }

            var existeProducto = await context.Productos.AnyAsync(x => x.id_producto == dto.id_producto);
            if (!existeProducto)
            {
                return BadRequest($"El producto con ID {dto.id_producto} no existe.");
            }

            var existePersonal = await context.Personal.AnyAsync(x => x.ci_p == dto.ci_p);
            if (!existePersonal)
            {
                return BadRequest($"El personal con cédula {dto.ci_p} no existe.");
            }

            // Consultar el stock actual del producto en el depósito de origen
            var stockOrigen = await context.StockDepositos
                .FirstOrDefaultAsync(x => x.id_deposito == dto.id_dep_origen && x.id_producto == dto.id_producto);

            // Validar si el depósito de origen cuenta con existencias suficientes
            if (stockOrigen == null || stockOrigen.cantidad < dto.cantidad_tr)
            {
                return BadRequest($"El depósito de origen no cuenta con suficiente stock del producto. Stock actual: {(stockOrigen?.cantidad ?? 0)}");
            }

            // Descontar la cantidad trasladada del almacén de origen
            stockOrigen.cantidad -= dto.cantidad_tr;

            // Incrementar o crear el stock en el almacén de destino
            var stockDestino = await context.StockDepositos
                .FirstOrDefaultAsync(x => x.id_deposito == dto.id_dep_destino && x.id_producto == dto.id_producto);

            if (stockDestino != null)
            {
                stockDestino.cantidad += dto.cantidad_tr;
            }
            else
            {
                // Si no existía el producto catalogado en el depósito destino, se crea una fila inicial
                stockDestino = new StockDeposito
                {
                    id_deposito = dto.id_dep_destino,
                    id_producto = dto.id_producto,
                    cantidad = dto.cantidad_tr,
                    cantidad_min = 1 // Valor mínimo inicial por defecto
                };
                context.StockDepositos.Add(stockDestino);
            }

            var traslado = mapper.Map<Traslado>(dto);
            context.Traslados.Add(traslado);
            
            // EF Core ejecuta las actualizaciones del stock y el insert del traslado en una sola transacción implícita al llamar a SaveChangesAsync
            await context.SaveChangesAsync();
            return Ok(traslado);
        }
    }
}

