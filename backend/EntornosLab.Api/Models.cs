namespace EntornosLab.Api;

public class Usuario
{
    public Guid Id { get; set; }
    public string SubjectSso { get; set; } = "";
    public string Correo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Rol { get; set; } = "Estudiante";
    public bool Activo { get; set; } = true;
    public bool RequiereCambioContrasena { get; set; }
    public DateTime? ContrasenaCambiadaEn { get; set; }
}
public class Asignatura { public Guid Id {get;set;} public string Codigo {get;set;}=""; public string Nombre {get;set;}=""; }
public class Oferta { public Guid Id {get;set;} public Guid AsignaturaId {get;set;} public Guid DocenteId {get;set;} public string Periodo {get;set;}=""; public string Paralelo {get;set;}=""; public int Cupo {get;set;} public string Estado {get;set;}="Borrador"; }
public class Matricula { public Guid Id {get;set;} public Guid UsuarioId {get;set;} public Guid OfertaId {get;set;} public bool Activa {get;set;}=true; public DateTime CreadaEn {get;set;}=DateTime.UtcNow; }
public class Plantilla { public Guid Id {get;set;} public Guid OfertaId {get;set;} public int Revision {get;set;} public int Nivel {get;set;} public string[] Herramientas {get;set;}=[]; public string Fase {get;set;}="Pending"; public string? NombreCr {get;set;} public string? NamespaceCr {get;set;} public string? UidCr {get;set;} public string? ImagenTag {get;set;} }
public class Laboratorio { public Guid Id {get;set;} public Guid OfertaId {get;set;} public Guid MatriculaId {get;set;} public Guid PlantillaId {get;set;} public int TiempoInactividadMinutos {get;set;}=30; public string Fase {get;set;}="Pending"; public string? NombreCr {get;set;} public string? NamespaceCr {get;set;} public string? UidCr {get;set;} public string? UrlAcceso {get;set;} public DateTime? UltimaActividad {get;set;} public DateTime? ObservadoEn {get;set;} public DateTime? FinalizadoEn {get;set;} }
public class Solicitud { public Guid Id {get;set;} public Guid ActorId {get;set;} public Guid? PlantillaId {get;set;} public Guid? LaboratorioId {get;set;} public string Tipo {get;set;}=""; public string Ambito {get;set;}=""; public Guid ClaveRepeticion {get;set;} public string HashContenido {get;set;}=""; public string Estado {get;set;}="EnCola"; public DateTime CreadaEn {get;set;}=DateTime.UtcNow; public DateTime? ReclamoHasta {get;set;} }
public class Evento { public Guid Id {get;set;} public Guid SolicitudId {get;set;} public Guid? LaboratorioId {get;set;} public string Alias {get;set;}=""; public Guid CorrelacionId {get;set;} public string? Fase {get;set;} public string MensajeSanitizado {get;set;}=""; public DateTime OcurridoEn {get;set;}=DateTime.UtcNow; }
