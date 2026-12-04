# EntornosLab Backend

API ASP.NET Core .NET 11 para la gestión de laboratorios académicos. PostgreSQL guarda las ofertas, matrículas, plantillas y estados de las solicitudes. Los endpoints de negocio requieren autenticación y aplican autorización por usuario.

- [OpenAPI de los endpoints implementados](docs/api/openapi_implementado.json)
- [Plan de despliegue en Render y Supabase](docs/despliegue.md)
- [Flujo de GitHub Actions](.github/workflows/backend.yml)

## Ejecutar en desarrollo

Requiere el SDK de `global.json` y una base PostgreSQL. Configura `ConnectionStrings__EntornosLab` en tu terminal o en el almacén de secretos de .NET. Usa una base de desarrollo para estos comandos.

```powershell
dotnet restore backend/EntornosLab.Api --locked-mode
dotnet run --project backend/EntornosLab.Api -- --migrate
# Opcional en una base vacía
dotnet run --project backend/EntornosLab.Api -- --seed-demo
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project backend/EntornosLab.Api -- --urls http://127.0.0.1:5087
```

Verifica `/salud/lista`. La API expone `/openapi/v1.json` en Development. Para ensayar el panel de estudiante con los datos ficticios, genera un token local antes de iniciar la API.

```powershell
$token = dotnet user-jwts create --project backend/EntornosLab.Api --name 'demo:alumno' --audience http://localhost:5087 --valid-for 30m --output token
Invoke-RestMethod http://127.0.0.1:5087/api/v1/mis-cursos -Headers @{ Authorization = "Bearer $token" }
```

## Ejecutar las pruebas

Configura `ConnectionStrings__EntornosLab` para una base de ensayo vacía y exclusiva cuyo nombre empiece con `entornoslab_verificacion_`. El verificador aplica, revierte y reconstruye las migraciones.

```powershell
dotnet restore backend/EntornosLab.Verificacion --locked-mode
dotnet run --project backend/EntornosLab.Verificacion --no-restore
```

Cada pull request a `main` ejecuta los 20 casos de PostgreSQL y una prueba de arranque del contenedor. El despliegue en Render se solicita desde GitHub Actions cuando el entorno de integración esté configurado.
