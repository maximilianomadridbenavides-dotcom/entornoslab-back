using EntornosLab.Api;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using System.Text.Json;
var connection=Environment.GetEnvironmentVariable("ConnectionStrings__EntornosLab")??throw new Exception("Configurar base de verificación vacía y exclusiva");
if(!(new NpgsqlConnectionStringBuilder(connection).Database?.StartsWith("entornoslab_verificacion_")??false))throw new Exception("La verificación destructiva exige una base exclusiva entornoslab_verificacion_...");
var options=new DbContextOptionsBuilder<EntornosDbContext>().UseNpgsql(connection,x=>x.MigrationsHistoryTable("__ef_migrations","configuracion")).Options;
EntornosDbContext Db()=>new(options);
var results=new List<object>();
async Task Reject(string name,Func<EntornosDbContext,Task> action,string code="23514") { await using var db=Db(); await using var tx=await db.Database.BeginTransactionAsync(); try {await action(db);await db.SaveChangesAsync();throw new Exception("Se aceptó: "+name);}catch(Exception ex) when(ex is PostgresException pg&&pg.SqlState==code || ex.InnerException is PostgresException p&&p.SqlState==code) {results.Add(new{name,resultado="correcto",sqlState=code});} }
await using(var db=Db()) {await db.Database.MigrateAsync();await db.Database.MigrateAsync();await DemoSeed.Run(db);results.Add(new{name="Migración desde cero y reaplicación",resultado="correcto"});}
Guid alumno,docente,oferta,plantilla,matricula,materia;
await using(var db=Db()) {alumno=await db.Usuarios.Where(x=>x.Rol=="Estudiante").Select(x=>x.Id).SingleAsync();docente=await db.Usuarios.Where(x=>x.Rol=="Docente").Select(x=>x.Id).SingleAsync();oferta=await db.Ofertas.Select(x=>x.Id).SingleAsync();plantilla=await db.Plantillas.Select(x=>x.Id).SingleAsync();matricula=await db.Matriculas.Select(x=>x.Id).SingleAsync();materia=await db.Asignaturas.Select(x=>x.Id).SingleAsync();}
await Reject("Matrícula duplicada",db=>{db.Add(new Matricula{Id=Guid.NewGuid(),UsuarioId=alumno,OfertaId=oferta});return Task.CompletedTask;},"23505");
await Reject("Cupo cero",async db=>{var o=await db.Ofertas.FindAsync(oferta);o!.Cupo=0;});
await Reject("Nivel fuera de rango",db=>{db.Add(new Plantilla{Id=Guid.NewGuid(),OfertaId=oferta,Revision=2,Nivel=4});return Task.CompletedTask;});
await Reject("Revisión de plantilla duplicada",db=>{db.Add(new Plantilla{Id=Guid.NewGuid(),OfertaId=oferta,Revision=1,Nivel=1});return Task.CompletedTask;},"23505");
await Reject("Configuración de revisión inmutable",async db=>{var p=await db.Plantillas.FindAsync(plantilla);p!.Nivel=2;});
await Reject("Laboratorio sin oferta abierta",db=>{db.Add(new Laboratorio{Id=Guid.NewGuid(),OfertaId=oferta,MatriculaId=matricula,PlantillaId=plantilla});return Task.CompletedTask;});
await using(var db=Db()){(await db.Ofertas.FindAsync(oferta))!.Estado="Abierta";await db.SaveChangesAsync();}
await Reject("Laboratorio sin plantilla Ready",db=>{db.Add(new Laboratorio{Id=Guid.NewGuid(),OfertaId=oferta,MatriculaId=matricula,PlantillaId=plantilla});return Task.CompletedTask;});
// Ready solo en la base aislada de pruebas; no representa un operador ejecutado.
await using(var db=Db()){(await db.Plantillas.FindAsync(plantilla))!.Fase="Ready";await db.SaveChangesAsync();}
var labId=Guid.NewGuid();var requestId=Guid.NewGuid();var key=Guid.NewGuid();
await using(var db=Db()){await using var tx=await db.Database.BeginTransactionAsync();db.Add(new Laboratorio{Id=labId,OfertaId=oferta,MatriculaId=matricula,PlantillaId=plantilla});await db.SaveChangesAsync();db.Add(new Solicitud{Id=requestId,ActorId=alumno,LaboratorioId=labId,Tipo="SolicitarLaboratorio",Ambito="laboratorios",ClaveRepeticion=key,HashContenido=new string('a',64)});await db.SaveChangesAsync();db.Add(new Evento{Id=Guid.NewGuid(),SolicitudId=requestId,LaboratorioId=labId,Alias="laboratoriosSolicitar",CorrelacionId=Guid.NewGuid(),MensajeSanitizado="Solicitud local de prueba"});await db.SaveChangesAsync();await tx.CommitAsync();results.Add(new{name="Escritura transaccional de reserva solicitud y evento",resultado="correcto"});}
await Reject("Segunda reserva para matrícula",db=>{db.Add(new Laboratorio{Id=Guid.NewGuid(),OfertaId=oferta,MatriculaId=matricula,PlantillaId=plantilla});return Task.CompletedTask;},"23505");
await Reject("Retiro de matrícula con reserva",async db=>{(await db.Matriculas.FindAsync(matricula))!.Activa=false;});
await Reject("Inactividad inferior al mínimo",async db=>{(await db.Laboratorios.FindAsync(labId))!.TiempoInactividadMinutos=4;});
await Reject("Actor ajeno a solicitud",db=>{db.Add(new Solicitud{Id=Guid.NewGuid(),ActorId=docente,LaboratorioId=labId,Tipo="SolicitarLaboratorio",Ambito="laboratorios",ClaveRepeticion=Guid.NewGuid(),HashContenido=new string('b',64)});return Task.CompletedTask;});
await Reject("Repetición de clave por actor y ámbito",db=>{db.Add(new Solicitud{Id=Guid.NewGuid(),ActorId=alumno,LaboratorioId=labId,Tipo="SolicitarLaboratorio",Ambito="laboratorios",ClaveRepeticion=key,HashContenido=new string('a',64)});return Task.CompletedTask;},"23505");
await Reject("Evento inmutable",async db=>{var e=await db.Eventos.FirstAsync();e.MensajeSanitizado="Cambio";});
await Reject("Integridad referencial",db=>{db.Add(new Plantilla{Id=Guid.NewGuid(),OfertaId=Guid.NewGuid(),Revision=1,Nivel=1});return Task.CompletedTask;},"23503");
await Reject("Plantilla de otra oferta",async db=>{var o=new Oferta{Id=Guid.NewGuid(),AsignaturaId=materia,DocenteId=docente,Periodo="2026-B",Paralelo="GR2",Cupo=3,Estado="Abierta"};db.Add(o);await db.SaveChangesAsync();var p=new Plantilla{Id=Guid.NewGuid(),OfertaId=o.Id,Revision=1,Nivel=1,Fase="Ready"};db.Add(p);await db.SaveChangesAsync();db.Add(new Laboratorio{Id=Guid.NewGuid(),OfertaId=oferta,MatriculaId=matricula,PlantillaId=p.Id});});
await using(var db=Db()){await using(var tx=await db.Database.BeginTransactionAsync()){db.Add(new Asignatura{Id=Guid.NewGuid(),Codigo="ROLLBACK",Nombre="Temporal"});await db.SaveChangesAsync();await tx.RollbackAsync();}if(await db.Asignaturas.AnyAsync(x=>x.Codigo=="ROLLBACK"))throw new Exception("Rollback fallido");results.Add(new{name="Rollback no deja datos parciales",resultado="correcto"});}
// Último cupo: dos conexiones independientes compiten, sin matrículas fuera de cupo.
var raceOffer=Guid.NewGuid();var users=new[]{Guid.NewGuid(),Guid.NewGuid()};
await using(var db=Db()){db.Add(new Oferta{Id=raceOffer,AsignaturaId=materia,DocenteId=docente,Periodo="2026-B",Paralelo="RACE",Cupo=1});foreach(var id in users)db.Add(new Usuario{Id=id,SubjectSso="race:"+id,Correo=id+"@example.test",Nombre="Prueba"});await db.SaveChangesAsync();}
var outcomes=await Task.WhenAll(users.Select(async id=>{await using var db=Db();db.Add(new Matricula{Id=Guid.NewGuid(),UsuarioId=id,OfertaId=raceOffer});try{await db.SaveChangesAsync();return true;}catch(DbUpdateException ex) when(ex.InnerException is PostgresException p&&p.SqlState=="23514"){return false;}}));
if(outcomes.Count(x=>x)!=1)throw new Exception("Carrera de cupo fallida");results.Add(new{name="Dos conexiones por último cupo",resultado="correcto"});
await using(var db=Db()){await db.GetService<IMigrator>().MigrateAsync("0");await db.Database.MigrateAsync();if(await db.Usuarios.AnyAsync())throw new Exception("Recreación no vacía");results.Add(new{name="Reversión completa y reconstrucción desde migraciones",resultado="correcto"});}
Console.WriteLine(JsonSerializer.Serialize(new{motor="PostgreSQL real",casos=results.Count,resultados=results},new JsonSerializerOptions{WriteIndented=true}));
