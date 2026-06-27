using Microsoft.EntityFrameworkCore;
using ApiJBA.Entidades;

namespace ApiJBA
{
    /// <summary>
    /// Contexto de la base de datos de Entity Framework Core para la aplicación.
    /// Define los mapeos entre las clases de entidad en C# y las tablas físicas en SQL Server,
    /// además de configurar las restricciones de claves y el comportamiento de borrado en cascada.
    /// </summary>
    public class ApplicationDbContext : DbContext
    {
        /// <summary>
        /// Inicializa una nueva instancia de la clase <see cref="ApplicationDbContext"/> con opciones configuradas en Startup.
        /// </summary>
        /// <param name="options">Opciones de configuración del contexto (por ejemplo, la cadena de conexión).</param>
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        // --- DbSets: Mapeos directos a tablas de base de datos ---

        /// <summary>Tabla del personal o empleados con accesos al sistema.</summary>
        public DbSet<Personal> Personal { get; set; }

        /// <summary>Tabla de registro de auditoría (operaciones realizadas por el personal).</summary>
        public DbSet<Operacion> Operaciones { get; set; }

        /// <summary>Tabla de proveedores externos de insumos/donaciones.</summary>
        public DbSet<Proveedor> Proveedores { get; set; }

        /// <summary>Tabla de los representantes o tutores legales de los alumnos.</summary>
        public DbSet<Representante> Representantes { get; set; }

        /// <summary>Tabla con los expedientes de los alumnos del preescolar.</summary>
        public DbSet<Alumno> Alumnos { get; set; }

        /// <summary>Cabecera de las órdenes de colaboración/donación.</summary>
        public DbSet<Colaboracion> Colaboraciones { get; set; }

        /// <summary>Detalles de los productos solicitados en las colaboraciones.</summary>
        public DbSet<DetalleColaboracion> DetalleColaboraciones { get; set; }

        /// <summary>Cabecera del registro de mercancía o donaciones recibidas.</summary>
        public DbSet<Recepcion> Recepciones { get; set; }

        /// <summary>Detalles físicos de la mercancía recibida (cantidades, fechas de vencimiento).</summary>
        public DbSet<DetalleRecepcion> DetalleRecepciones { get; set; }

        /// <summary>Configuración de las aulas o secciones disponibles en el ciclo escolar.</summary>
        public DbSet<Matricula> Matriculas { get; set; }

        /// <summary>Historial o registro de inscripciones activas (relación Alumno-Aula).</summary>
        public DbSet<Inscripcion> Inscripciones { get; set; }

        /// <summary>Almacenes o depósitos físicos (incluye depósitos de aulas y el depósito general).</summary>
        public DbSet<Deposito> Depositos { get; set; }

        /// <summary>Stock actual y cantidades mínimas de productos en cada depósito.</summary>
        public DbSet<StockDeposito> StockDepositos { get; set; }

        /// <summary>Productos o insumos catalogados en el sistema.</summary>
        public DbSet<Producto> Productos { get; set; }

        /// <summary>Categorías de clasificación de los productos.</summary>
        public DbSet<Categoria> Categorias { get; set; }

        /// <summary>Registro de la jornada de entrada/salida (asistencias) del personal.</summary>
        public DbSet<Asistencia> Asistencias { get; set; }

        /// <summary>Historial de traslados de mercancía o productos entre depósitos/aulas.</summary>
        public DbSet<Traslado> Traslados { get; set; }

        /// <summary>
        /// Configura el modelo y las relaciones de base de datos utilizando el Fluent API de Entity Framework Core.
        /// Se sobreescribe para especificar comportamientos de eliminación y claves foráneas explícitas.
        /// </summary>
        /// <param name="modelBuilder">Constructor de modelos utilizado para la configuración del esquema.</param>
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // =========================================================================
            // 1. Relación: Personal - Operaciones (Auditoría)
            // Si se elimina un personal, se eliminan en cascada sus logs de operaciones.
            // =========================================================================
            modelBuilder.Entity<Operacion>()
                .HasOne(o => o.Personal)
                .WithMany(p => p.Operaciones)
                .HasForeignKey(o => o.ci_p)
                .OnDelete(DeleteBehavior.Cascade);

            // =========================================================================
            // 2. Relaciones: Colaboración
            // Restricción de borrado para evitar inconsistencias si un proveedor, representante
            // o empleado tiene colaboraciones asociadas.
            // =========================================================================
            modelBuilder.Entity<Colaboracion>()
                .HasOne(c => c.Proveedor)
                .WithMany(p => p.Colaboraciones)
                .HasForeignKey(c => c.id_proveedor)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Colaboracion>()
                .HasOne(c => c.Representante)
                .WithMany(r => r.Colaboraciones)
                .HasForeignKey(c => c.ci_representante)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Colaboracion>()
                .HasOne(c => c.Personal)
                .WithMany(p => p.Colaboraciones)
                .HasForeignKey(c => c.ci_p)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================================================================
            // 3. Relaciones: DetalleColaboracion
            // Si se borra la orden (Colaboración), se borran en cascada todos sus detalles.
            // =========================================================================
            modelBuilder.Entity<DetalleColaboracion>()
                .HasOne(d => d.Colaboracion)
                .WithMany(c => c.Detalles)
                .HasForeignKey(d => d.id_orden)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<DetalleColaboracion>()
                .HasOne(d => d.Producto)
                .WithMany(p => p.DetalleColaboraciones)
                .HasForeignKey(d => d.id_producto)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<DetalleColaboracion>()
                .HasOne(d => d.Deposito)
                .WithMany(dep => dep.DetalleColaboraciones)
                .HasForeignKey(d => d.id_deposito)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================================================================
            // 4. Relaciones: Recepción
            // La recepción tiene una relación uno a uno opcional con la orden de colaboración.
            // =========================================================================
            modelBuilder.Entity<Recepcion>()
                .HasOne(r => r.Colaboracion)
                .WithOne(c => c.Recepcion)
                .HasForeignKey<Recepcion>(r => r.id_orden)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Recepcion>()
                .HasOne(r => r.Personal)
                .WithMany(p => p.Recepciones)
                .HasForeignKey(r => r.ci_p)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================================================================
            // 5. Relaciones: DetalleRecepción
            // Si se borra la cabecera de recepción, se borran en cascada sus detalles.
            // =========================================================================
            modelBuilder.Entity<DetalleRecepcion>()
                .HasOne(d => d.Recepcion)
                .WithMany(r => r.Detalles)
                .HasForeignKey(d => d.id_recepcion)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<DetalleRecepcion>()
                .HasOne(d => d.Producto)
                .WithMany(p => p.DetalleRecepciones)
                .HasForeignKey(d => d.id_producto)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================================================================
            // 6. Relaciones: Matrícula
            // Mapea al docente (Personal) asignado al salón.
            // =========================================================================
            modelBuilder.Entity<Matricula>()
                .HasOne(m => m.Personal)
                .WithMany(p => p.Matriculas)
                .HasForeignKey(m => m.ci_p)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================================================================
            // 7. Relaciones: Inscripción
            // Si se elimina el aula o el expediente del alumno, se borra la inscripción asociada.
            // =========================================================================
            modelBuilder.Entity<Inscripcion>()
                .HasOne(i => i.Matricula)
                .WithMany(m => m.Inscripciones)
                .HasForeignKey(i => i.id_aula)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Inscripcion>()
                .HasOne(i => i.Alumno)
                .WithMany(a => a.Inscripciones)
                .HasForeignKey(i => i.ci_alumno)
                .OnDelete(DeleteBehavior.Cascade);

            // =========================================================================
            // 8. Relación: Alumno - Representante
            // Evita borrar a un representante si existen alumnos (hijos) registrados bajo su tutela.
            // =========================================================================
            modelBuilder.Entity<Alumno>()
                .HasOne(a => a.Representante)
                .WithMany(r => r.Alumnos)
                .HasForeignKey(a => a.ci_representante)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================================================================
            // 9. Relaciones: StockDeposito
            // Si se elimina un depósito o un producto, se elimina automáticamente su registro de stock.
            // =========================================================================
            modelBuilder.Entity<StockDeposito>()
                .HasOne(s => s.Deposito)
                .WithMany(d => d.StockDepositos)
                .HasForeignKey(s => s.id_deposito)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<StockDeposito>()
                .HasOne(s => s.Producto)
                .WithMany(p => p.StockDepositos)
                .HasForeignKey(s => s.id_producto)
                .OnDelete(DeleteBehavior.Cascade);

            // =========================================================================
            // 10. Relación: Producto - Categoría
            // No se puede eliminar una categoría si hay productos registrados en ella.
            // =========================================================================
            modelBuilder.Entity<Producto>()
                .HasOne(p => p.Categoria)
                .WithMany(c => c.Productos)
                .HasForeignKey(p => p.id_categoria)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================================================================
            // 11. Relación: Asistencia
            // Al borrar un personal, se borran en cascada todas sus marcas de asistencia.
            // =========================================================================
            modelBuilder.Entity<Asistencia>()
                .HasOne(a => a.Personal)
                .WithMany(p => p.Asistencias)
                .HasForeignKey(a => a.ci_p)
                .OnDelete(DeleteBehavior.Cascade);

            // =========================================================================
            // 12. Relaciones: Traslado
            // Registra el movimiento de stock. Restringe borrado de depósitos, productos
            // o personal si existen registros de traslado históricos.
            // =========================================================================
            modelBuilder.Entity<Traslado>()
                .HasOne(t => t.DepositoOrigen)
                .WithMany()
                .HasForeignKey(t => t.id_dep_origen)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Traslado>()
                .HasOne(t => t.DepositoDestino)
                .WithMany()
                .HasForeignKey(t => t.id_dep_destino)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Traslado>()
                .HasOne(t => t.Producto)
                .WithMany(p => p.Traslados)
                .HasForeignKey(t => t.id_producto)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Traslado>()
                .HasOne(t => t.Personal)
                .WithMany(p => p.Traslados)
                .HasForeignKey(t => t.ci_p)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}

