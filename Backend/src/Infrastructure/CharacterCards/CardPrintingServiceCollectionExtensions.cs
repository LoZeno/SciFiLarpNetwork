using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardTemplate;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadCards;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemCards;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceCards;

namespace SciFiLarpNetwork.Backend.Infrastructure.CharacterCards;

public static class CardPrintingServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>Registers the Typst card renderers, configured from the <c>CardPrinting</c> section.</summary>
        public IServiceCollection AddCardPrinting(IConfiguration configuration)
        {
            services.Configure<CardPrintingOptions>(configuration.GetSection(CardPrintingOptions.SectionName));
            services.AddSingleton<TypstRenderer>();
            services.AddSingleton<ICharacterCardRenderer, TypstCharacterCardRenderer>();
            services.AddSingleton<IItemCardRenderer, TypstItemCardRenderer>();
            services.AddSingleton<ISubstanceCardRenderer, TypstSubstanceCardRenderer>();
            services.AddSingleton<IDatapadCardRenderer, TypstDatapadCardRenderer>();
            services.AddSingleton<IAccessCardRenderer, TypstAccessCardRenderer>();
            services.AddSingleton<IPlugCardRenderer, TypstPlugCardRenderer>();
            return services;
        }
    }
}
