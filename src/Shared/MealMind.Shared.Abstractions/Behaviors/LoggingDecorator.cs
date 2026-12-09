using System.Diagnostics;
using MealMind.Shared.Abstractions.Events.Core;
using MealMind.Shared.Abstractions.Exception;
using MealMind.Shared.Abstractions.Kernel.Events;
using MealMind.Shared.Abstractions.QueriesAndCommands.Commands;
using MealMind.Shared.Abstractions.QueriesAndCommands.Notifications;
using MealMind.Shared.Abstractions.QueriesAndCommands.Queries;
using MealMind.Shared.Contracts.Result;
using Microsoft.Extensions.Logging;

namespace MealMind.Shared.Abstractions.Behaviors;

public class LoggingDecorator
{
    [Decorator]
    public sealed class QueryHandler<TQuery, TResponse> : IQueryHandler<TQuery, TResponse>
        where TQuery : IQuery<TResponse>
    {
        private readonly ILogger<QueryHandler<TQuery, TResponse>> _logger;
        private readonly IQueryHandler<TQuery, TResponse> _innerHandler;

        public QueryHandler(ILogger<QueryHandler<TQuery, TResponse>> logger,
            IQueryHandler<TQuery, TResponse> innerHandler)
        {
            _logger = logger;
            _innerHandler = innerHandler;
        }

        public async Task<Result<TResponse>> Handle(TQuery query, CancellationToken cancellationToken = default)
        {
            var requestName = typeof(TQuery).Name;

            var stopwatch = Stopwatch.StartNew();

            _logger.LogInformation(
                "{Timestamp} | Handling {RequestName}",
                DateTime.UtcNow,
                requestName);

            Result<TResponse> result;
            try
            {
                result = await _innerHandler.Handle(query, cancellationToken);
            }
            catch (DomainException ex)
            {
                result = Result<TResponse>.BadRequest(ex.Message);
            }
            catch (System.Exception ex)
            {
                result = Result<TResponse>.InternalServerError("An unexpected error occurred while processing the command.");
                _logger.LogError(ex,
                    "{Timestamp} | {RequestName} Error handling | {ElapsedMilliseconds}ms",
                    DateTime.UtcNow,
                    requestName,
                    stopwatch.ElapsedMilliseconds);
            }

            if (result.IsSuccess)
            {
                stopwatch.Stop();
                _logger.LogInformation(
                    "{Timestamp} | Handled successfully {RequestName} | {ElapsedMilliseconds}ms",
                    DateTime.UtcNow,
                    requestName,
                    stopwatch.ElapsedMilliseconds);
            }
            else
            {
                stopwatch.Stop();
                _logger.LogError(
                    "{Timestamp} | {RequestName} Error handling | {ElapsedMilliseconds}ms | {ResultMessage}",
                    DateTime.UtcNow,
                    requestName,
                    stopwatch.ElapsedMilliseconds,
                    result.Message
                );
            }

            return result;
        }
    }

    [Decorator]
    public sealed class CommandHandler<TCommand, TResponse> : ICommandHandler<TCommand, TResponse>
        where TCommand : ICommand<TResponse>
    {
        private readonly ILogger<CommandHandler<TCommand, TResponse>> _logger;
        private readonly ICommandHandler<TCommand, TResponse> _innerHandler;

        public CommandHandler(ILogger<CommandHandler<TCommand, TResponse>> logger,
            ICommandHandler<TCommand, TResponse> innerHandler)
        {
            _logger = logger;
            _innerHandler = innerHandler;
        }

        public async Task<Result<TResponse>> Handle(TCommand command, CancellationToken cancellationToken = default)
        {
            var requestName = typeof(TCommand).Name;

            var stopwatch = Stopwatch.StartNew();

            _logger.LogInformation(
                "{Timestamp} | Handling {RequestName}",
                DateTime.UtcNow,
                requestName);

            Result<TResponse> result;
            try
            {
                result = await _innerHandler.Handle(command, cancellationToken);
            }
            catch (DomainException ex)
            {
                result = Result<TResponse>.BadRequest(ex.Message);
            }
            catch (System.Exception ex)
            {
                result = Result<TResponse>.InternalServerError("An unexpected error occurred while processing the command.");
                _logger.LogError(ex,
                    "{Timestamp} | {RequestName} Error handling | {ElapsedMilliseconds}ms",
                    DateTime.UtcNow,
                    requestName,
                    stopwatch.ElapsedMilliseconds);
            }

            if (result.IsSuccess)
            {
                stopwatch.Stop();
                _logger.LogInformation(
                    "{Timestamp} | Handled successfully {RequestName} | {ElapsedMilliseconds}ms",
                    DateTime.UtcNow,
                    requestName,
                    stopwatch.ElapsedMilliseconds);
            }
            else
            {
                stopwatch.Stop();
                _logger.LogError(
                    "{Timestamp} | {RequestName} Error handling | {ElapsedMilliseconds}ms | {ResultMessage}",
                    DateTime.UtcNow,
                    requestName,
                    stopwatch.ElapsedMilliseconds,
                    result.Message
                );
            }

            return result;
        }
    }

    [Decorator]
    public sealed class BaseCommandHandler<TBaseCommand> : ICommandHandler<TBaseCommand>
        where TBaseCommand : ICommand
    {
        private readonly ILogger<BaseCommandHandler<TBaseCommand>> _logger;
        private readonly ICommandHandler<TBaseCommand> _innerHandler;

        public BaseCommandHandler(ILogger<BaseCommandHandler<TBaseCommand>> logger,
            ICommandHandler<TBaseCommand> innerHandler)
        {
            _logger = logger;
            _innerHandler = innerHandler;
        }

        public async Task<Result> Handle(TBaseCommand command, CancellationToken cancellationToken = default)
        {
            var requestName = typeof(TBaseCommand).Name;

            var stopwatch = Stopwatch.StartNew();

            _logger.LogInformation(
                "{Timestamp} | Handling {RequestName}",
                DateTime.UtcNow,
                requestName);

            Result result;
            try
            {
                result = await _innerHandler.Handle(command, cancellationToken);
            }
            catch (DomainException ex)
            {
                result = Result.BadRequest(ex.Message);
            }
            catch (System.Exception ex)
            {
                result = Result.InternalServerError("An unexpected error occurred while processing the command.");
                _logger.LogError(ex,
                    "{Timestamp} | {RequestName} Error handling | {ElapsedMilliseconds}ms",
                    DateTime.UtcNow,
                    requestName,
                    stopwatch.ElapsedMilliseconds);
            }

            if (result.IsSuccess)
            {
                stopwatch.Stop();
                _logger.LogInformation(
                    "{Timestamp} | Handled successfully {RequestName} | {ElapsedMilliseconds}ms",
                    DateTime.UtcNow,
                    requestName,
                    stopwatch.ElapsedMilliseconds);
            }
            else
            {
                stopwatch.Stop();
                _logger.LogError(
                    "{Timestamp} | {RequestName} Error handling | {ElapsedMilliseconds}ms | {ResultMessage}",
                    DateTime.UtcNow,
                    requestName,
                    stopwatch.ElapsedMilliseconds,
                    result.Message
                );
            }

            return result;
        }
    }

    [Decorator]
    public sealed class EventHandler<TEvent> : IEventHandler<TEvent>
        where TEvent : IEvent
    {
        private readonly ILogger<EventHandler<TEvent>> _logger;
        private readonly INotificationHandler<TEvent> _innerHandler;

        public EventHandler(ILogger<EventHandler<TEvent>> logger, INotificationHandler<TEvent> innerHandler)
        {
            _logger = logger;
            _innerHandler = innerHandler;
        }

        public async Task Handle(TEvent notification, CancellationToken cancellationToken = default)
        {
            var requestName = typeof(TEvent).Name;
            var stopwatch = Stopwatch.StartNew();

            _logger.LogInformation(
                "{Timestamp} | Handling {RequestName}",
                DateTime.UtcNow,
                requestName);

            try
            {
                await _innerHandler.Handle(notification, cancellationToken);

                stopwatch.Stop();
                _logger.LogInformation(
                    "{Timestamp} | Handled successfully {RequestName} | {ElapsedMilliseconds}ms",
                    DateTime.UtcNow,
                    requestName,
                    stopwatch.ElapsedMilliseconds);
            }
            catch (System.Exception ex)
            {
                stopwatch.Stop();
                _logger.LogError(ex,
                    "{Timestamp} | {RequestName} Error handling | {ElapsedMilliseconds}ms",
                    DateTime.UtcNow,
                    requestName,
                    stopwatch.ElapsedMilliseconds);
                throw;
            }
        }
    }

    [Decorator]
    public sealed class DomainEventHandler<TDomainEvent> : IDomainNotificationHandler<TDomainEvent>
        where TDomainEvent : IDomainEvent
    {
        private readonly ILogger<DomainEventHandler<TDomainEvent>> _logger;
        private readonly INotificationHandler<TDomainEvent> _innerHandler;

        public DomainEventHandler(ILogger<DomainEventHandler<TDomainEvent>> logger,
            INotificationHandler<TDomainEvent> innerHandler)
        {
            _logger = logger;
            _innerHandler = innerHandler;
        }

        public async Task Handle(TDomainEvent notification, CancellationToken cancellationToken = default)
        {
            var requestName = typeof(TDomainEvent).Name;
            var stopwatch = Stopwatch.StartNew();

            _logger.LogInformation(
                "{Timestamp} | Handling {RequestName}",
                DateTime.UtcNow,
                requestName);

            try
            {
                await _innerHandler.Handle(notification, cancellationToken);

                stopwatch.Stop();
                _logger.LogInformation(
                    "{Timestamp} | Handled successfully {RequestName} | {ElapsedMilliseconds}ms",
                    DateTime.UtcNow,
                    requestName,
                    stopwatch.ElapsedMilliseconds);
            }
            catch (System.Exception ex)
            {
                stopwatch.Stop();
                _logger.LogError(ex,
                    "{Timestamp} | {RequestName} Error handling | {ElapsedMilliseconds}ms",
                    DateTime.UtcNow,
                    requestName,
                    stopwatch.ElapsedMilliseconds);
                throw;
            }
        }
    }
}
