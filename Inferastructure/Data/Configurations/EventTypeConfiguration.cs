using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class EventTypeConfiguration : IEntityTypeConfiguration<EventType>
    {
        public void Configure(EntityTypeBuilder<EventType> builder)
        {

           
                builder.HasKey(e => e.EventTypeId).HasName("PK__EventTyp__A9216B1F8F1399EB");

                builder.HasIndex(e => e.Code, "UQ__EventTyp__A25C5AA7FE1D93BB").IsUnique();

                builder.Property(e => e.EventTypeId).HasColumnName("EventTypeID");
                builder.Property(e => e.Code).HasMaxLength(50);
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.Description).HasMaxLength(100);
                builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.EventTypeCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_EventType_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.EventTypeDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__EventType__Deact__76619304");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.EventTypeUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_EventType_UserModified");
           
        }
    }
}