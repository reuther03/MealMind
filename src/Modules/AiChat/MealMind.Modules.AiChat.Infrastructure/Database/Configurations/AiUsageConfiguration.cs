using MealMind.Modules.AiChat.Domain.AiUsage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MealMind.Modules.AiChat.Infrastructure.Database.Configurations;

public class AiUsageConfiguration : IEntityTypeConfiguration<AiUsage>
{
    public void Configure(EntityTypeBuilder<AiUsage> builder)
    {
        builder.ToTable("AiUsages");
        builder.HasKey(x => new { x.UserId, x.Day, x.Kind });
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(50);
    }
}
