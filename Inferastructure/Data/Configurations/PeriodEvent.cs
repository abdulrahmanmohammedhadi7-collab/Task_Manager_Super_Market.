using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PeriodEventConfiguration : IEntityTypeConfiguration<PeriodEvent>
    {
        public void Configure(EntityTypeBuilder<PeriodEvent> builder)
        {

                builder.HasKey(e => e.EventId).HasName("PK__PeriodEv__7944C8703B3B4801");

                builder.Property(e => e.EventId).HasColumnName("EventID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.EventTime)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.EventTypeId).HasColumnName("EventTypeID");
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.Note).HasMaxLength(200);
                builder.Property(e => e.PeriodId).HasColumnName("PeriodID");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PeriodEventCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PeriodEvents_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PeriodEventDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__PeriodEve__Deact__00750D23");

                builder.HasOne(d => d.EventType).WithMany(p => p.PeriodEvents)
                    .HasForeignKey(d => d.EventTypeId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PeriodEve__Event__79C80F94");

                builder.HasOne(d => d.Period).WithMany(p => p.PeriodEvents)
                    .HasForeignKey(d => d.PeriodId)
                    .HasConstraintName("FK__PeriodEve__Perio__78D3EB5B");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PeriodEventUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PeriodEvents_UserModified");

        }
    }
}

