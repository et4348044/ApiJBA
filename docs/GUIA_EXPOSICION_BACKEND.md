# 🎓 Guía de Exposición de Proyecto: Backend del Preescolar Juan Bautista Arismendi

Esta guía ha sido redactada de forma profesional para servirte de apoyo durante la preparación y defensa de tu exposición de Servicio Comunitario, enfocada exclusivamente en el **Backend (API)** de la aplicación.

---

## 📌 1. Introducción y Contexto del Proyecto

El sistema del **Preescolar Juan Bautista Arismendi** es una solución web diseñada para la automatización de procesos administrativos y académicos. 
El **Backend (API)** actúa como el motor central del sistema. Su propósito es proveer seguridad, lógica de negocio robusta, almacenamiento transaccional de datos y una auditoría rigurosa sobre todas las acciones que realizan los operadores (sistemas, directores, subdirectores y secretarias).

---

## 🏛️ 2. Arquitectura del Backend y Pila Tecnológica

Al explicar la arquitectura del backend al jurado, debes resaltar los siguientes puntos técnicos clave:

*   **Framework Principal:** `.NET 10.0` y `ASP.NET Core Web API`. Es una plataforma multiplataforma moderna de alto rendimiento, optimizada para responder con la menor latencia posible.
*   **Patrón Arquitectónico:** **Controladores (REST API)** con una arquitectura desacoplada. Los controladores exponen los endpoints que el frontend de Angular consume mediante formato JSON.
*   **Acceso a Datos (ORM):** `Entity Framework Core (v8)`. Se utiliza para mapear objetos de C# a tablas en la base de datos SQL Server, lo que evita escribir SQL directo y previene inyecciones SQL de forma nativa.
*   **Rendimiento Premium:** **DbContext Pooling (`AddDbContextPool`)**. Al registrar la conexión en `Startup.cs`, se reutilizan las instancias del contexto de base de datos en lugar de crearlas y destruirlas en cada petición, ideal para servidores con recursos de CPU limitados.
*   **Mapeo Automatizado:** `AutoMapper (v13)`. Copia propiedades entre DTOs (Data Transfer Objects) y Entidades de base de datos de manera limpia, evitando código repetitivo y previniendo errores de referencia circular.

---

## 🛡️ 3. Seguridad y Control de Acceso (El Núcleo del Backend)

Este es uno de los apartados más fuertes del proyecto. El sistema implementa tres niveles de seguridad:

### A. Autenticación mediante JWT (JSON Web Tokens)
*   **Flujo sin estado:** La API no almacena sesiones en memoria (sesiones stateless). En su lugar, cuando el usuario inicia sesión (`POST /api/personal/login`), se le genera un Token JWT firmado digitalmente con un algoritmo simétrico de alta seguridad (`HmacSha256`).
*   **Duración Estricta:** El token expira exactamente a los **5 minutos** (`ClockSkew = TimeSpan.Zero`). Esto previene el secuestro de sesiones en computadoras de uso compartido.
*   **Renovación Dinámica:** Si el usuario está activo, el frontend solicita automáticamente un nuevo token al endpoint `/api/personal/refresh-token` en segundo plano, dándole otros 5 minutos de sesión sin interrumpir su trabajo.

### B. Políticas de Autorización basadas en Claims (Ramas de Acceso)
Las políticas se configuran centralizadamente en `Startup.cs`:
1.  **NivelOperativo (Nivel 7 al 10):** Permite el acceso a secretarias (7), subdirectores (8), directores (9) y sistemas (10) a los endpoints del sistema. El personal general (nivel < 7) no puede iniciar sesión.
2.  **NivelAdministrador (Nivel >= 9):** Restringe las operaciones más delicadas (como desactivación o control total) exclusivamente a directores y desarrolladores.

### C. Validación de Jerarquía Interna (Regla de Oro en Código)
El backend cuenta con validación jerárquica en base al claim `"Nivel"`. En los métodos de creación, modificación y cambio de estado del personal, el sistema valida que **un usuario no pueda realizar acciones sobre un usuario de nivel superior al suyo, ni ascender a nadie por encima de su propio rango**.

---

## 📊 4. Sistema de Auditoría y Trazabilidad (Audit Log)

Para cumplir con estrictas normas de control interno, el backend implementa una tabla de **Operaciones** que registra de manera imborrable cada acción crítica sobre las cuentas de usuario:

*   **Eventos Auditados:** Creación (`CREAR_PERSONAL`), Modificación (`MODIFICAR_PERSONAL`), Desactivación (`DESACTIVAR_PERSONAL`) y Reactivación (`ACTIVAR_PERSONAL`).
*   **Campos de Registro:** Cédula del autor de la acción (`ci_p`), fecha y hora del evento, Cédula del usuario afectado (`registro_id`) y el tipo de operación.
*   **Endpoints de Consulta para Auditoría:**
    *   `GET /api/personal/{ci}/creador`: Devuelve quién dio de alta a un usuario.
    *   `GET /api/personal/{ci}/modificadores`: Devuelve la lista ordenada en el tiempo de todos los usuarios que han modificado a esa cuenta.
    *   `GET /api/personal/{ci}/desactivador`: Consulta qué empleado suspendió el acceso a un determinado registro.

---

## ⚙️ 5. Lógica de Procesos Clave

Durante tu defensa, debes mencionar cómo el backend automatiza procesos que de otro modo requerirían manipulación manual propensa a errores:

```mermaid
graph TD
    A[Inicio de Promoción Escolar] --> B[Obtener Inscripciones y Aulas]
    B --> C{¿Está en Sala de 5?}
    C -- Sí --> D[Graduar Alumno: Estado = 0]
    D --> E[Registrar Motivo: Egresado]
    D --> F[Remover de Inscripción Activa]
    C -- No --> G[Promover al siguiente nivel: Sala 3 -> 4, 4 -> 5]
    G --> H[Incrementar Edad del Alumno + 1]
    G --> I[Actualizar Inscripción a nueva Aula/Sección]
    E & F & I --> J[Guardar Cambios Transaccionalmente en BD]
```

### A. Promoción Escolar Automática (`promocionar`)
Ubicado en `AlumnosController.cs`, este endpoint procesa de manera masiva el cambio de año escolar:
*   Si un alumno cursa **Sala de 5 Años**, el backend entiende que egresa del preescolar: lo marca como inactivo (`estado = 0`), le asigna la causa `"Graduado / Egresado"` y lo elimina del registro de inscripciones activas del salón actual.
*   Si cursa **Sala de 3 o 4 Años**, es promovido automáticamente a la siguiente sala del mismo turno y sección (ej: Sala 3 Sección A pasa a Sala 4 Sección A), incrementando su edad registrada y modificando su motivo a `"Promovido"`.

### B. Sincronización Automática de Aulas con Depósitos
En `DepositosController.cs`, cada vez que se lista el inventario, el backend sincroniza las aulas configuradas en el módulo de matrícula con la tabla de depósitos. Si se crea una nueva sección o salón, el sistema automáticamente genera un depósito local asignado a ella para que los docentes puedan gestionar los materiales del aula.

### C. Traslado Transaccional de Insumos entre Almacenes
En `TrasladosController.cs`, el proceso descuenta existencias en el depósito de origen e incrementa o crea el stock correspondiente en el destino en un solo bloque. Gracias a Entity Framework Core, esto se ejecuta en una **transacción implícita**, asegurando que si ocurre un fallo a mitad de camino, la base de datos vuelve a su estado original evitando la duplicidad o pérdida fantasma de insumos.

---

## 🎙️ 6. Guión Recomendado para la Exposición

| Diapositiva | Título | Qué decir (Resumen del discurso) |
| :--- | :--- | :--- |
| **1** | **Portada y Objetivo** | *"Buenas tardes, distinguidos miembros del jurado. En esta defensa de Servicio Comunitario les presentaré el Backend del sistema escolar para el Preescolar Juan Bautista Arismendi. El objetivo principal ha sido diseñar un motor seguro, transaccional e íntegro que simplifique el control de matrículas, alumnos, personal e inventario."* |
| **2** | **Arquitectura y Tecnologías** | *"El backend fue desarrollado con ASP.NET Core sobre .NET 10. Para garantizar la eficiencia en el servidor local de la institución, implementamos DbContext Pooling con Entity Framework Core, reduciendo el consumo de memoria ram y acelerando las consultas. Usamos AutoMapper para transformar entidades en DTOs y evitar fugas de información sensible."* |
| **3** | **Seguridad y Jerarquías** | *"En el área de seguridad, desarrollamos autenticación mediante JWT (JSON Web Tokens) con una expiración exacta de 5 minutos, complementada con un refresco automático si el usuario muestra actividad. Implementamos políticas de autorización basadas en Claims y validaciones jerárquicas en código, asegurando que un operador no pueda crear, alterar o desactivar a un usuario con mayor nivel de rango que él."* |
| **4** | **Sistema de Auditoría** | *"Para responder a las necesidades de control institucional, diseñamos un sistema de Logs de Auditoría. A través de la tabla 'Operaciones', el sistema registra de forma automática la cédula del autor, la fecha y el tipo de acción crítica realizada en el módulo de personal, permitiendo rastrear el creador y los modificadores históricos de cada usuario."* |
| **5** | **Procesos Automatizados** | *"El sistema resuelve de manera automática dos grandes desafíos: la Promoción de Año Escolar, que procesa el egreso de los alumnos de Sala de 5 y promueve a Sala 4 y 5 al resto de manera inteligente; y los Traslados de Inventario, que administran de forma transaccional el flujo de materiales e insumos entre almacenes y aulas."* |
| **6** | **Demostración y Cierre** | *(Muestra el Swagger UI de la API)*: *"Aquí pueden observar la documentación OpenAPI interactiva generada con Swagger, donde se visualizan y prueban los endpoints protegidos bajo el esquema de seguridad Bearer Token. Muchas gracias por su atención, quedo abierto a su ciclo de preguntas."* |

---

## ❓ 7. Posibles Preguntas del Jurado (Y cómo responderlas)

> [!TIP]
> Mantén la calma, habla con seguridad y utiliza los términos técnicos descritos en las respuestas a continuación.

*   **Pregunta: ¿Por qué el token JWT dura solo 5 minutos? ¿No es molesto para el usuario?**
    *   *Respuesta:* "Dura 5 minutos por razones de seguridad de la información. Al ser un sistema escolar usado en equipos compartidos, si un usuario deja su puesto abierto, el token expira rápidamente. Para el usuario no es molesto, ya que implementamos un endpoint de refresco (`refresh-token`) en el backend. Si el frontend detecta actividad del mouse o teclado antes del minuto 5, renueva silenciosamente el token por 5 minutos más sin cerrar la sesión."
*   **Pregunta: ¿Qué es el DbContext Pooling y por qué decidieron usarlo en el Startup?**
    *   *Respuesta:* "El DbContext Pooling es una técnica de optimización en ASP.NET Core que mantiene un conjunto de instancias de conexión activas en memoria (un pool). En lugar de crear una nueva instancia de `ApplicationDbContext` para cada petición HTTP (lo que consume procesamiento de CPU), la API toma una del pool y la devuelve al terminar. Esto mejora drásticamente el rendimiento del sistema en servidores pequeños como los que posee la escuela."
*   **Pregunta: ¿Cómo evitaron las inyecciones SQL si la base de datos se comunica con variables externas como la cédula?**
    *   *Respuesta:* "Entity Framework Core utiliza de manera nativa consultas parametrizadas en SQL Server a través de LINQ. Esto significa que cuando evaluamos `x => x.ci_p == ci`, el motor de base de datos trata el valor de `ci` estrictamente como un parámetro de datos y nunca como código ejecutable, neutralizando cualquier intento de inyección SQL."
*   **Pregunta: ¿Cómo validan en el backend que una secretaria no intente cambiar su nivel para ser administradora?**
    *   *Respuesta:* "Esto se valida en dos capas del backend. Primero, las políticas de autorización restringen el acceso a nivel operativo (niveles 7 al 10). Segundo, implementamos validación jerárquica en código dentro de los métodos `Post` y `Put` de `PersonalController`. El backend extrae el claim de `Nivel` del token del usuario que hace la solicitud y lo compara con el nivel que se intenta asignar. Si el nivel asignado es mayor al nivel de quien edita, el servidor rechaza la petición con un código HTTP `403 Forbidden`."
*   **Pregunta: ¿Por qué eliminan al alumno de la tabla de inscripciones al graduarse, pero conservan su expediente?**
    *   *Respuesta:* "El expediente en la tabla `Alumnos` se conserva por historial académico del preescolar y auditoría escolar, marcando su estado como inactivo (0). Sin embargo, se elimina de las `Inscripciones` activas porque esa tabla representa únicamente las asignaciones de salones del periodo académico en curso, lo que libera el cupo físico para el próximo año."
