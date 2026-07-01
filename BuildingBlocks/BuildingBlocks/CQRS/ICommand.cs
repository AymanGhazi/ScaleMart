using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BuildingBlocks.CQRS
{
    /// <summary>
    /// Return no Commands 
    /// <summary/>
    public interface ICommand : ICommand<Unit>
    {

    }
    /// <summary>
    ///  return Generic Commands with a response type TResponse   
    /// <typeparam name="TResponse">The type of the response.</typeparam>
    /// <summary/>
    public interface ICommand<out TResponse> : IRequest<TResponse>
    {

    }
}
