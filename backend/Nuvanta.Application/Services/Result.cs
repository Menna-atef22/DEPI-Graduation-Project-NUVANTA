#pragma warning disable CS1591 // property names are self-describing; the types are documented
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Services
{
    /// <summary>The outcome of a service call that returns no value: success, or a failure with a message and a stable error code such as <c>NOT_FOUND</c>.</summary>
    public class Result
    {
        public bool IsSuccess { get; }
        public string? Error { get; }
        public string? ErrorCode { get; }

        /// <summary>Creates a result.</summary>
        public Result(bool isSuccess, string? error, string? errorCode)
        {
            IsSuccess = isSuccess;
            Error = error;
            ErrorCode = errorCode;
        }
    }
}
