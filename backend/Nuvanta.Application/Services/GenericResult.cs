using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Services
{
    public class GenericResult<T> : Result
    {
        public T? Value { get; set; }
        public GenericResult(bool isSuccess, T? value, string? error, string? errorCode) : base(isSuccess, error, errorCode)
        {
            Value = value;
        }
        public static GenericResult<T> Success(T value)
            => new GenericResult<T>(true, value, string.Empty, string.Empty);

        public static GenericResult<T> Failure(string code, string message)
            => new GenericResult<T>(false, default, message, code);
    }
}

