#pragma warning disable CS1591 // property names are self-describing; the types are documented
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Services
{
    /// <summary>A <see cref="Result"/> that also carries a value on success.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    public class GenericResult<T> : Result
    {
        public T? Value { get; set; }
        /// <summary>Creates a result.</summary>
        public GenericResult(bool isSuccess, T? value, string? error, string? errorCode) : base(isSuccess, error, errorCode)
        {
            Value = value;
        }
        /// <summary>
        /// Creates a successful result.
        /// </summary>
        /// <param name="value">The value.</param>
        public static GenericResult<T> Success(T value)
            => new GenericResult<T>(true, value, string.Empty,string.Empty);

        /// <summary>
        /// Creates a failed result.
        /// </summary>
        /// <param name="code">The stable error code.</param>
        /// <param name="message">The message.</param>
        public static GenericResult<T> Failure(string code, string message)
            => new GenericResult<T>(false, default, message, code);
    }
}
