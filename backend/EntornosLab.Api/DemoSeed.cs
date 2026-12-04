using Microsoft.EntityFrameworkCore;
namespace EntornosLab.Api;
public static class DemoSeed {
 public static async Task Run(EntornosDbContext db) {
  if(await db.Usuarios.AnyAsync()) throw new InvalidOperationException("Seed solo sobre una base de desarrollo vacía.");
  var docente=new Usuario{Id=Guid.NewGuid(),SubjectSso="demo:docente",Correo="docente@example.test",Nombre="Docente demo",Rol="Docente"};
  var alumno=new Usuario{Id=Guid.NewGuid(),SubjectSso="demo:alumno",Correo="alumno@example.test",Nombre="Estudiante demo"};
  var materia=new Asignatura{Id=Guid.NewGuid(),Codigo="ICCD654",Nombre="Sistemas operativos"};
  var oferta=new Oferta{Id=Guid.NewGuid(),AsignaturaId=materia.Id,DocenteId=docente.Id,Periodo="2026-B",Paralelo="GR1CC",Cupo=30};
  var matricula=new Matricula{Id=Guid.NewGuid(),UsuarioId=alumno.Id,OfertaId=oferta.Id};
  var plantilla=new Plantilla{Id=Guid.NewGuid(),OfertaId=oferta.Id,Revision=1,Nivel=1,Herramientas=["gcc","openmpi-bin"]};
  await using var tx=await db.Database.BeginTransactionAsync();
  db.AddRange(docente,alumno,materia,oferta,matricula,plantilla);await db.SaveChangesAsync();await tx.CommitAsync();
 }
}
