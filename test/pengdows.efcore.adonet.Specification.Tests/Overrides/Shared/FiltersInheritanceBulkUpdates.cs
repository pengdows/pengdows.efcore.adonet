namespace pengdows.efcore.adonet.Specification.Tests;

public abstract partial class FiltersInheritanceBulkUpdatesAdoNetTest<THost>
{
    public partial class AdoNetFixture
    {
        protected override void OnModelCreating(
            global::Microsoft.EntityFrameworkCore.ModelBuilder modelBuilder,
            global::Microsoft.EntityFrameworkCore.DbContext context)
        {
            base.OnModelCreating(modelBuilder, context);

            modelBuilder.Entity<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.Plant>()
                .HasDiscriminator(plant => plant.Genus)
                .HasValue<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.Rose>(
                    global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.PlantGenus.Rose)
                .HasValue<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.Daisy>(
                    global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.PlantGenus.Daisy)
                .IsComplete(true);

            modelBuilder.Entity<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.Country>()
                .Property(country => country.Id).ValueGeneratedNever();
            modelBuilder.Entity<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.Eagle>()
                .HasMany(eagle => eagle.Prey).WithOne().HasForeignKey(prey => prey.EagleId).IsRequired(false);
            modelBuilder.Entity<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.Animal>()
                .HasDiscriminator().IsComplete(true);
            modelBuilder.Entity<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.Animal>()
                .Property(animal => animal.Species).HasMaxLength(100);

            modelBuilder.Entity<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.Coke>()
                .Property(drink => drink.Carbonation).HasColumnName("CokeCO2");
            modelBuilder.Entity<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.Coke>()
                .Property(drink => drink.SugarGrams).HasColumnName("SugarGrams");
            modelBuilder.Entity<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.Coke>()
                .Property(drink => drink.CaffeineGrams).HasColumnName("CaffeineGrams");
            modelBuilder.Entity<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.Lilt>()
                .Property(drink => drink.Carbonation).HasColumnName("LiltCO2");
            modelBuilder.Entity<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.Lilt>()
                .Property(drink => drink.SugarGrams).HasColumnName("SugarGrams");
            modelBuilder.Entity<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.Tea>()
                .Property(drink => drink.CaffeineGrams).HasColumnName("CaffeineGrams");

            modelBuilder.Entity<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.AnimalQuery>()
                .HasNoKey().ToSqlQuery("SELECT * FROM Animals");
            modelBuilder.Entity<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.KiwiQuery>()
                .HasDiscriminator().HasValue("Kiwi");
            modelBuilder.Entity<global::Microsoft.EntityFrameworkCore.TestModels.InheritanceModel.EagleQuery>()
                .HasDiscriminator().HasValue("Eagle");
        }
    }
}
