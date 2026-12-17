using CorralPro.Application.DTOs;
using CorralPro.Domain.Entities;
using Mapster;

namespace CorralPro.Application.Mappings;

public sealed class MappingConfig : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<Farm, FarmBrandingDto>()
            .Map(dest => dest.TimeZone, src => src.Timezone);
    }
}
