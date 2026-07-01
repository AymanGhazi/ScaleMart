
using MediatR;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace BuildingBlocks.Behaviors
{
    public class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull, IRequest<TResponse>
        where TResponse : notnull
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            logger.LogInformation("Handling {RequestType} with content: {@Request} - response= {@response}", typeof(TRequest).Name, request, typeof(TResponse).Name);

            var timer = new Stopwatch();
            timer.Start();
            var resonse = await next();
            timer.Stop();
            var timerToken = timer.Elapsed;                                                                                               
            if (timerToken.Seconds > 3)
                logger.LogWarning("[PERFORMANCE] the request {request} took {timerToken}", typeof(TRequest).Name, timerToken.Seconds);
            logger.LogInformation("[END] Handled {request} With {response}", typeof(TRequest).Name, typeof(TResponse).Name);
            return resonse;
        }
    }
}
