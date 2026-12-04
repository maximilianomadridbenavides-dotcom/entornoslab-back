# Despliegue de EntornosLab en Render y Supabase

GitHub conserva el código. GitHub Actions ejecuta las pruebas y coordina el despliegue. Render ejecuta la API ASP.NET Core en un contenedor. Supabase aloja PostgreSQL. El navegador llama a la API por HTTPS. K3s constituye una integración posterior e independiente y el frontend conserva su propio repositorio.

## 1 Preparar Supabase

1. Mantén activo el proyecto de integración. Usa **SQL Editor** para comprobar que `configuracion.__ef_migrations` contiene `InitialModel` y `BusinessRules`.
2. En **Connect**, copia las coordenadas de **Session pooler** si ambos clientes usan IPv4. Usa el puerto `5432` del modo sesión. El usuario del pooler se escribe como `<rol>.<referencia-del-proyecto>`. [Conectar a PostgreSQL](https://supabase.com/docs/guides/database/connecting-to-postgres)
3. Reserva para GitHub Actions una conexión del rol propietario de los esquemas o del rol autorizado para todas las migraciones. Para la API, aplica [el SQL del rol de ejecución](../deploy/supabase_runtime.sql). Este rol tiene lectura sobre las tablas que ya consume la API y políticas RLS dirigidas a él.
4. Conéctate como administrador con `psql`, configura la contraseña del rol con `\password entornoslab_api` y luego ejecuta `ALTER ROLE entornoslab_api LOGIN;`. Introduce la contraseña solo en el prompt de `psql`. Usa una conexión con TLS verificado. El [certificado público de Supabase](../deploy/supabase-root.crt) está incluido en el contenedor.

La estructura y las reglas del entorno local se mantienen mediante las mismas migraciones. La creación del rol anterior solo corresponde a Supabase. Para una futura migración que agregue tablas o escrituras, revisa los permisos y las políticas de esas tablas al mismo tiempo.

## 2 Crear el servicio de la API en Render

Crea un **Web Service** desde el repositorio, elige la rama `main`, selecciona **Docker** y usa el `Dockerfile` de la raíz con contexto `.`. Deja **Auto-Deploy** desactivado para que GitHub Actions controle qué revisión se publica. El contenedor usa el puerto `10000`. Configura el control de salud en `/salud/lista`. Revisa el plan de Render antes de crear el servicio. [Docker en Render](https://render.com/docs/docker) · [Controles de salud](https://render.com/docs/health-checks)

| Variable en Render | Valor |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ConnectionStrings__EntornosLab` | Cadena Npgsql del rol `entornoslab_api` con TLS validado |
| `Identidad__TenantId` | ID del tenant de Microsoft Entra cuando esté registrado |
| `Identidad__Audience` | Audiencia de la API en Entra cuando esté registrada |
| `Cors__Origins__0` | Origen HTTPS exacto del frontend cuando tenga un dominio |

Formato de la conexión de ejecución. Copia el host, puerto y base de **Connect** y adapta el usuario al rol de lectura.

```text
Host=<host>;Port=5432;Database=postgres;Username=entornoslab_api.<ref>;Password=<secreto>;SSL Mode=VerifyFull;Root Certificate=/app/certs/supabase-root.crt;Maximum Pool Size=10;Include Error Detail=false
```

Para autenticar usuarios reales, registra la aplicación en Entra, habilita el alcance delegado `access_as_user` y provisiona la cuenta en EntornosLab. Hasta configurar Entra, verifica salud y el rechazo HTTP `401` en las rutas protegidas. Los tokens locales de desarrollo quedan circunscritos a Development.

### Configurar Supabase Auth para la semana 6

Para el piloto con Google y correo, configura `SupabaseAuth__Url` con el origen HTTPS del proyecto y `SupabaseAuth__PublishableKey` con su clave publicable. Usa esta configuración de identidad sin las variables de Entra. La API consulta el endpoint de usuario de Auth y vincula el identificador validado con `seguridad.usuarios.subject_sso` en el formato `supabase:<uuid>`.

1. En Supabase Auth, habilita correo y contraseña, exige la **contraseña actual** al cambiarla y desactiva el alta pública. Habilita Google con las credenciales OAuth del proyecto de EntornosLab. Mantén desactivados el acceso anónimo y otros proveedores durante la prueba. [Contraseñas](https://supabase.com/docs/guides/auth/password-security) · [Google](https://supabase.com/docs/guides/auth/social-sign-in/auth-google)
2. Crea administrativamente las identidades del piloto en Supabase Auth. Confirma la titularidad de los correos antes de habilitarlos. Para la cuenta temporal, genera una contraseña única y entrégala por un canal privado. Para Google, prueba la vinculación con el correo previamente autorizado. [Alta administrativa](https://supabase.com/docs/reference/javascript/auth-admin-createuser) · [Vinculación](https://supabase.com/docs/guides/auth/auth-identity-linking)
3. Aplica `Semana06PrimerAcceso` antes de arrancar la nueva API. Vincula cada UUID de Auth con el perfil correspondiente mediante una operación administrativa. Marca `requiere_cambio_contrasena = true` para las cuentas con contraseña temporal y verifica el rol de negocio. El proceso de Render solo puede escribir el estado de primer acceso y la fecha de cambio.
4. Para verificar la configuración, el intento de cambio con contraseña actual incorrecta debe ser rechazado. Prueba también Google, el bloqueo mientras hay un cambio pendiente y el acceso con una sesión nueva después de completar el cambio. Si Auth confirma el cambio pero falla la persistencia, el acceso queda bloqueado. El usuario puede volver a iniciar sesión con la última contraseña válida y completar un nuevo cambio asistido.

## 3 Configurar GitHub Actions

En **Settings → Environments** crea el entorno `integracion`. Carga estas dos credenciales como **Environment secrets** y la URL como **Environment variable**. [Entornos de despliegue en GitHub](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments)

| Nombre | Contenido |
| --- | --- |
| `SUPABASE_MIGRATION_CONNECTION` | Cadena Npgsql del rol de migración con host, puerto, base, usuario y contraseña. El workflow agrega `VerifyFull` y la ruta al certificado. |
| `RENDER_DEPLOY_HOOK` | URL privada del servicio, en **Settings → Deploy Hook** de Render. Usar la URL original, sin agregar parámetros. |
| `RENDER_PUBLIC_URL` | URL HTTPS del servicio con dominio `onrender.com` y sin barra final. |

Cada push a `main` y cada pull request hacia esa rama ejecuta los 20 casos contra un PostgreSQL 17 temporal. Después compila y arranca la imagen para probar salud y autorización en modo producción.

Cuando quieras publicar, abre **Actions → Backend EntornosLab → Run workflow**, elige `main` y activa **deploy**. El flujo vuelve a verificar el código, migra Supabase por EF Core y usa el hook con el SHA exacto. Solo concluye con éxito cuando Render responde con la revisión esperada, la base es accesible y `/api/v1/me` exige autenticación. [Deploy hooks de Render](https://render.com/docs/deploy-hooks)

## 4 Verificar y recuperar

- Prueba `/salud/viva` y `/salud/lista`. Verifica `/api/v1/me` con un access token institucional solo cuando Entra esté operativo.
- En Supabase, ejecuta `SELECT "MigrationId" FROM configuracion.__ef_migrations ORDER BY 1;` y `SELECT paralelo, cupo FROM academico.ofertas;`.
- Para cambios de estructura, planifica migraciones compatibles con la revisión anterior y protege los datos antes de aplicar cambios destructivos. Ante un fallo de aplicación, vuelve al despliegue anterior desde Render si es compatible con el esquema vigente. La reversión de aplicación y la de base son operaciones independientes.
- El verificador que revierte migraciones se ejecuta solo en la base temporal de CI. El despliegue utiliza el comando `--migrate`, que aplica únicamente migraciones pendientes.
