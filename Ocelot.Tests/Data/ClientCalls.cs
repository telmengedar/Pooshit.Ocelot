using System;
using System.Globalization;
using System.Linq.Expressions;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Tests.Data;

/// <summary>
/// methods without an sql translation which are computed in C#
/// </summary>
public static class ClientCalls {

    /// <summary>
    /// formats a value
    /// </summary>
    /// <param name="value">input of the method</param>
    /// <returns>result of the method</returns>
    public static string Format(object value) {
        return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
    }

    /// <summary>
    /// joins values
    /// </summary>
    /// <param name="values">input of the method</param>
    /// <returns>result of the method</returns>
    public static string Join(params object[] values) {
        return string.Join("-", values);
    }

    /// <summary>
    /// determines whether a value is null
    /// </summary>
    /// <param name="value">input of the method</param>
    /// <returns>result of the method</returns>
    public static bool IsNull(object value) {
        return value == null;
    }

    /// <summary>
    /// determines whether two values are equal
    /// </summary>
    /// <param name="left">input of the method</param>
    /// <param name="right">input of the method</param>
    /// <returns>result of the method</returns>
    public static bool Same(object left, object right) {
        return Equals(left, right);
    }

    /// <summary>
    /// doubles a number
    /// </summary>
    /// <param name="value">input of the method</param>
    /// <returns>result of the method</returns>
    public static int Twice(int value) {
        return value * 2;
    }

    /// <summary>
    /// halves a number
    /// </summary>
    /// <param name="value">input of the method</param>
    /// <returns>result of the method</returns>
    public static int Half(double value) {
        return (int)(value / 2);
    }

    /// <summary>
    /// replaces a missing number
    /// </summary>
    /// <param name="value">input of the method</param>
    /// <returns>result of the method</returns>
    public static int OrMissing(int? value) {
        return value ?? -1;
    }

    /// <summary>
    /// compares a value to seven
    /// </summary>
    /// <param name="value">input of the method</param>
    /// <returns>result of the method</returns>
    public static int CompareToSeven(IComparable value) {
        return value.CompareTo(7);
    }

    /// <summary>
    /// length of a text
    /// </summary>
    /// <param name="value">input of the method</param>
    /// <returns>result of the method</returns>
    public static int Length(string value) {
        return value.Length;
    }

    /// <summary>
    /// builds a constant token
    /// </summary>
    /// <param name="value">input of the method</param>
    /// <returns>result of the method</returns>
    public static ISqlToken Token(object value) {
        return DB.Constant(value);
    }

    /// <summary>
    /// passes a token on
    /// </summary>
    /// <param name="field">input of the method</param>
    /// <returns>result of the method</returns>
    public static ISqlToken Wrap(ISqlToken field) {
        return DB.Coalesce(field, DB.Constant(0));
    }

    /// <summary>
    /// passes the first of several tokens on
    /// </summary>
    /// <param name="tokens">input of the method</param>
    /// <returns>result of the method</returns>
    public static ISqlToken First(params ISqlToken[] tokens) {
        return Wrap(tokens[0]);
    }

    /// <summary>
    /// token of the property picked by a selector
    /// </summary>
    /// <param name="selector">selector of a property</param>
    /// <returns>result of the method</returns>
    public static ISqlToken Select(Expression<Func<Sample, object>> selector) {
        return DB.Property(selector);
    }

    /// <summary>
    /// constant of the type name of a field
    /// </summary>
    /// <param name="field">input of the method</param>
    /// <returns>result of the method</returns>
    public static ISqlToken TypeName(IDBField field) {
        return DB.Constant(field.GetType().Name);
    }
}
