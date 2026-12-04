#nullable enable
using System;
using DigiTFactory.Libraries.CommandRepository.Postgres.Configuration;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace DigiTFactory.Libraries.CommandRepository.Postgres.Extensions
{
    /// <summary>
    /// Расширения для регистрации Event Store в DI контейнере.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Регистрирует Event Store с PostgreSQL хранилищем.
        /// Стратегия задаётся через <paramref name="configureOptions"/>.
        /// </summary>
        /// <typeparam name="TBoundedContext">Тип ограниченного контекста.</typeparam>
        /// <typeparam name="TAnemicModel">Тип анемичной модели.</typeparam>
        /// <param name="services">Коллекция сервисов.</param>
        /// <param name="connectionString">Строка подключения к PostgreSQL.</param>
        /// <param name="configureOptions">Настройки Event Store (стратегия, интервал snapshot, схема).</param>
        /// <param name="configureNpgsql">Настройки Npgsql потребителя: migrations assembly, retry и другие provider-опции.</param>
        /// <returns>Коллекция сервисов.</returns>
        public static IServiceCollection AddEventStorePostgres<TBoundedContext, TAnemicModel>(
            this IServiceCollection services,
            string connectionString,
            Action<EventStoreOptions>? configureOptions = null,
            Action<NpgsqlDbContextOptionsBuilder>? configureNpgsql = null)
            where TBoundedContext : IBoundedContext
            where TAnemicModel : IAnemicModel<TBoundedContext>
        {
            var options = new EventStoreOptions();
            configureOptions?.Invoke(options);

            services.AddSingleton(options);

            services.AddDbContext<EventStoreDbContext>(dbOptions =>
                dbOptions.UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsAssembly(typeof(EventStoreDbContext).Assembly.GetName().Name);
                    configureNpgsql?.Invoke(npgsql);
                }));
            switch (options.Strategy)
            {
                case EventStoreStrategy.FullEventSourcing:
                    // Full ES требует доменный IEventStreamRehydrator<TBoundedContext, TAnemicModel>.
                    // Без него DI явно падает вместо молчаливого пустого replay.
                    services.AddScoped<FullEventSourcingRepository<TBoundedContext, TAnemicModel>>();
                    services.AddScoped<IEventStoreRepository<TBoundedContext, TAnemicModel>>(sp =>
                        sp.GetRequiredService<FullEventSourcingRepository<TBoundedContext, TAnemicModel>>());
                    break;

                case EventStoreStrategy.SnapshotAfterN:
                    services.AddScoped<
                        IEventStoreRepository<TBoundedContext, TAnemicModel>,
                        SnapshotRepository<TBoundedContext, TAnemicModel>>();
                    break;

                case EventStoreStrategy.StateOnly:
                    services.AddScoped<
                        IEventStoreRepository<TBoundedContext, TAnemicModel>,
                        StateOnlyRepository<TBoundedContext, TAnemicModel>>();
                    break;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(options.Strategy),
                        options.Strategy,
                        "Unknown EventStoreStrategy");
            }

            // Регистрация IAnemicModelRepository для обратной совместимости с SeedWorks
            services.AddScoped<IAnemicModelRepository<TBoundedContext, TAnemicModel>>(sp =>
                sp.GetRequiredService<IEventStoreRepository<TBoundedContext, TAnemicModel>>());

            return services;
        }

        /// <summary>
        /// Регистрирует библиотечный Rebuild из Event Store. Требует доменный IEventProjector
        /// (применение одного события к проекции) в том же контейнере.
        /// </summary>
        public static IServiceCollection AddEventStoreRebuild<TBoundedContext>(this IServiceCollection services)
            where TBoundedContext : IBoundedContext
        {
            services.AddScoped<IRebuildService<TBoundedContext>, EventStoreRebuildService<TBoundedContext>>();
            return services;
        }
    }
}
