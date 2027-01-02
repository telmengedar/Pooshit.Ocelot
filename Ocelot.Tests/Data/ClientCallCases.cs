using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Numerics;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Data;

/// <summary>
/// predicates passing captured values to methods computed in C#, each with its C# evaluation
/// </summary>
public static class ClientCallCases {

    /// <summary>
    /// creates the table and inserts the sample rows
    /// </summary>
    /// <param name="entitymanager">access to an empty database</param>
    /// <returns>stored rows</returns>
    public static Sample[] Store(IEntityManager entitymanager) {
        entitymanager.Create<Sample>();
        PreparedOperation insert = entitymanager.Insert<Sample>()
                                                .Columns(r => r.Text, r => r.Dbl, r => r.Dec, r => r.Big, r => r.A, r => r.B, r => r.Kind, r => r.Maybe, r => r.MaybeBig, r => r.Tiny, r => r.Mask, r => r.Flt, r => r.Huge, r => r.Small)
                                                .Prepare();
        foreach ((string text, int number) in new[] { ("7", 7), ("7-2", 1), ("Second", 3), ("-7", -14), ("True", 14), ("x", 0) })
            insert.Execute(text, 0.0, 0.0m, 0L, number, 1, SampleKind.None, null, null, (byte)0, SampleKind.None, 0.0f, new BigInteger(0), (short)0);
        return entitymanager.Load<Sample>().ExecuteEntities().ToArray();
    }

    static TestCaseData Case(string name, Expression<Func<Sample, bool>> predicate) {
        return new TestCaseData(predicate, predicate.Compile()).SetArgDisplayNames(name);
    }

    /// <summary>
    /// predicates returning the same rows on every database
    /// </summary>
    public static IEnumerable<TestCaseData> Shared {
        get {
            int number = 7;
            int two = 2;
            double fraction = 7;
            int? missing = null;
            int? present = 7;
            SampleKind kind = SampleKind.Second;
            bool flag = false;
            int[] numbers = new int[7];
            object text = "x";
            object boxed = 7;
            object row = new Sample { A = 14 };
            List<int> list = [1, 2, 3, 4, 5, 6, 7];

            yield return Case("BoxedNumber", r => r.Text == ClientCalls.Format(number));
            yield return Case("FrameworkMethod", r => r.Text == Convert.ToString((object)number));
            yield return Case("StaticEquals", r => r.A > 0 && object.Equals(number, 7));
            yield return Case("TwoBoxedArguments", r => r.A > 0 && ClientCalls.Same(number, number));
            yield return Case("BoxedArgumentOfInstanceCall", r => r.A > 0 && number.Equals((object)7));
            yield return Case("BoxedMissingNumber", r => r.A > 0 && ClientCalls.IsNull(missing));
            yield return Case("NegatedResult", r => r.A == 7 || !ClientCalls.IsNull(missing) && r.A == 1);
            yield return Case("ParameterArray", r => r.Text == ClientCalls.Join(number, two));
            yield return Case("BoxedEnum", r => r.Text == ClientCalls.Format(kind));
            yield return Case("BoxedDouble", r => r.Text == ClientCalls.Format(fraction));
            yield return Case("BoxedWidening", r => r.Text == ClientCalls.Format((double)number));
            yield return Case("BoxedNullable", r => r.Text == ClientCalls.Format(present));
            yield return Case("BoxedNegation", r => r.Text == ClientCalls.Format(-number));
            yield return Case("BoxedNot", r => r.Text == ClientCalls.Format(!flag));
            yield return Case("BoxedSum", r => r.Text == ClientCalls.Format(number + 0));
            yield return Case("BoxedArrayLength", r => r.Text == ClientCalls.Format(numbers.Length));
            yield return Case("NestedIntoTypedParameter", r => r.A == ClientCalls.Length(ClientCalls.Format(number)));
            yield return Case("NotEqual", r => r.Text != ClientCalls.Format(number));

            yield return Case("TypedDouble", r => r.A == ClientCalls.Half(number));
            yield return Case("TypedNullable", r => r.A == ClientCalls.OrMissing(number));
            yield return Case("TypedInterface", r => r.A == ClientCalls.CompareToSeven(number));
            yield return Case("TypedReferenceCast", r => r.A == ClientCalls.Length((string)text));
            yield return Case("TypedNegation", r => r.A == ClientCalls.Twice(-number));
            yield return Case("TypedArrayLength", r => r.A == ClientCalls.Twice(numbers.Length));
            yield return Case("TypedEnum", r => r.A == ClientCalls.Length(ClientCalls.Format((int)kind)));
            yield return Case("TypedSum", r => r.A == ClientCalls.Twice(number + 0));
            yield return Case("TypedAsCast", r => r.A == ClientCalls.Length(text as string));
            yield return Case("PropertyThroughCastIntoCall", r => r.A == ClientCalls.Twice(((ISampleRow)row).A) - 14);
            yield return Case("TypedUnboxing", r => r.A == ClientCalls.Twice((int)boxed));

            yield return Case("BoxedCallTarget", r => r.Text == ((object)number).ToString());
            yield return Case("HelperInsideHelper", r => r.Text == ClientCalls.Format(ClientCalls.Format(number)));
            yield return Case("BoundLambdaParameter", r => r.Text == ClientCalls.Format(list.Count(x => x > 0)));
        }
    }
}
