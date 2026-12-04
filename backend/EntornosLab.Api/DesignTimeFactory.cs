using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
namespace EntornosLab.Api;
public sealed class DesignTimeFactory:IDesignTimeDbContextFactory<EntornosDbContext> {
 public EntornosDbContext CreateDbContext(string[] args) {
  var cs=Environment.GetEnvironmentVariable("ConnectionStrings__EntornosLab")??"Host=127.0.0.1;Port=55432;Database=entornoslab;Username=entornoslab";
  return new(new DbContextOptionsBuilder<EntornosDbContext>().UseNpgsql(cs,x=>x.MigrationsHistoryTable("__ef_migrations","configuracion")).Options);
 }
}
