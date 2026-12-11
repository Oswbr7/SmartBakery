using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Infrastructure.Persistence.Configurations;

internal sealed class ExperimentConfiguration : IEntityTypeConfiguration<Experiment>
{
    public void Configure(EntityTypeBuilder<Experiment> builder)
    {
        builder.ToTable("experiments");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Name).HasMaxLength(Experiment.NameMaxLength).IsRequired();
        builder.Property(e => e.DatasetVersion).HasMaxLength(Experiment.DatasetVersionMaxLength).IsRequired();
        builder.Property(e => e.BestAlgorithm).HasMaxLength(Experiment.AlgorithmMaxLength).IsRequired();

        // JSONB nativo de PostgreSQL: se pueden consultar campos con SQL/JSON
        // sin agregar tablas por cada hiperparámetro.
        builder.Property(e => e.FeaturesJson).HasColumnType("jsonb");
        builder.Property(e => e.HyperparametersJson).HasColumnType("jsonb");
        builder.Property(e => e.MetricsJson).HasColumnType("jsonb");

        builder.HasIndex(e => e.CreatedAt);
    }
}
