using Microsoft.EntityFrameworkCore;
using MyMvcApp.Models; // Замени на пространство имен, где лежит твой класс MedicalEquipment

namespace MyMvcApp.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // Здесь указываем DbSet для каждой таблицы, которую хочешь создать
        public DbSet<MedicalEquipment> MedicalEquipments { get; set; }
        public DbSet<StaffMember> StaffMembers { get; set; }
        public DbSet<MaintenanceRecord> MaintenanceRecords { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<StaffAccreditation> StaffAccreditations { get; set; } 
        
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            
            // Опционально: если хочешь жестко задать имя таблицы без 's' на конце
            modelBuilder.Entity<MedicalEquipment>().ToTable("medical_equipment");
            modelBuilder.Entity<StaffMember>().ToTable("staff_members");
            modelBuilder.Entity<MaintenanceRecord>().ToTable("maintenance_records");
            modelBuilder.Entity<Department>().ToTable("departments");
            modelBuilder.Entity<StaffAccreditation>().ToTable("staff_accreditations");
            modelBuilder.Entity<StaffAccreditation>().HasOne(x => x.StaffMember).WithMany(x => x.Accreditations).HasForeignKey(x => x.StaffMemberId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Department>().HasIndex(x => x.Name).IsUnique();
        }
    }
}
