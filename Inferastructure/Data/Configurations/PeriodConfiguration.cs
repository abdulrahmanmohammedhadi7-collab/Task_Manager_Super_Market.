using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PeriodConfiguration : IEntityTypeConfiguration<Period>
    {
        public void Configure(EntityTypeBuilder<Period> builder)
        {

             builder.HasKey(e => e.PeriodId).HasName("PK__Periods__E521BB36A2A453A2");

                builder.ToTable(tb => tb.HasTrigger("TRG_PreventUpdateClosedPeriod"));

                builder.HasIndex(e => e.RegisterId, "UIX_OneOpenPeriodPerRegister")
                    .IsUnique()
                    .HasFilter("([IsClosed]=(0))");

                builder.Property(e => e.PeriodId).HasColumnName("PeriodID");
                builder.Property(e => e.ActualCashSar)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("ActualCashSAR");
                builder.Property(e => e.ActualCashYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("ActualCashYER");
                builder.Property(e => e.ClosedAt).HasPrecision(3);
                builder.Property(e => e.ClosedByUserId).HasColumnName("ClosedByUserID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.DifferenceSar)
                    .HasComputedColumnSql("(coalesce([ActualCashSAR],(0))-coalesce([ExpectedCashSAR],(0)))", true)
                    .HasColumnType("decimal(19, 2)")
                    .HasColumnName("DifferenceSAR");
                builder.Property(e => e.DifferenceYer)
                    .HasComputedColumnSql("(coalesce([ActualCashYER],(0))-coalesce([ExpectedCashYER],(0)))", true)
                    .HasColumnType("decimal(19, 2)")
                    .HasColumnName("DifferenceYER");
                builder.Property(e => e.ExpectedCashSar)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("ExpectedCashSAR");
                builder.Property(e => e.ExpectedCashYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("ExpectedCashYER");
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.Name).HasMaxLength(50);
                builder.Property(e => e.OpenedByUserId).HasColumnName("OpenedByUserID");
                builder.Property(e => e.OpeningCashSar)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("OpeningCashSAR");
                builder.Property(e => e.OpeningCashYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("OpeningCashYER");
                builder.Property(e => e.RegisterId).HasColumnName("RegisterID");
                builder.Property(e => e.StartDate)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");

                builder.HasOne(d => d.ClosedByUser).WithMany(p => p.PeriodClosedByUsers)
                    .HasForeignKey(d => d.ClosedByUserId)
                    .HasConstraintName("FK__Periods__ClosedB__595B4002");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PeriodCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Periods_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PeriodDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Periods__Deactiv__61F08603");

                builder.HasOne(d => d.OpenedByUser).WithMany(p => p.PeriodOpenedByUsers)
                    .HasForeignKey(d => d.OpenedByUserId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Periods__OpenedB__58671BC9");

                builder.HasOne(d => d.Register).WithOne(p => p.Period)
                    .HasForeignKey<Period>(d => d.RegisterId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Periods_Register");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PeriodUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Periods_UserModified");

        }
    }
}
