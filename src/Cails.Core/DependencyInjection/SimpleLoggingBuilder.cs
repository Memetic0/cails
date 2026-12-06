using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cails.Core.DependencyInjection;

internal sealed class SimpleLoggingBuilder(IServiceCollection services) : ILoggingBuilder
{
    public IServiceCollection Services { get; } = services;
}
