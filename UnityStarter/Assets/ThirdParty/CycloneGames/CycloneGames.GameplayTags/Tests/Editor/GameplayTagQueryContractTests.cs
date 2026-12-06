using System.Collections.Generic;
using CycloneGames.GameplayTags.Core;
using NUnit.Framework;

namespace CycloneGames.GameplayTags.Tests.Editor
{
    public sealed class GameplayTagQueryContractTests : GameplayTagContractTestFixture
    {
        [Test]
        public void Query_NestedFalseBitmask_DoesNotReuseStaleTrueBit_AndMatchesSpanPath()
        {
            GameplayTagQueryExpression root = All(
                All(Leaf(EGameplayTagQueryExprOperator.Any, A),
                    Leaf(EGameplayTagQueryExprOperator.Any, B)),
                Leaf(EGameplayTagQueryExprOperator.Any, C));
            GameplayTagContainer subject = Tags(A, B);

            bool bitmask = new GameplayTagQuery { RootExpression = root }.Matches(subject);
            bool span = new GameplayTagQuery { RootExpression = ForceSpanStack(root) }.Matches(subject);
            TestContext.WriteLine($"Nested false query: bitmask={bitmask}, span={span}");

            Multiple(() =>
            {
                Assert.That(bitmask, Is.False, "Root All must be false when its second child does not match C.");
                Assert.That(span, Is.False, "The equivalent large-stack query must return the same result.");
            });
        }

        [TestCase(64, -1)]
        [TestCase(64, 0)]
        [TestCase(64, 63)]
        [TestCase(65, -1)]
        [TestCase(65, 0)]
        [TestCase(65, 32)]
        [TestCase(65, 64)]
        public void Query_StackCapacityBoundary_MatchesReferenceModel(int liveDepth, int falseIndex)
        {
            var children = new List<GameplayTagQueryExpression>(liveDepth);
            for (int i = 0; i < liveDepth; i++)
            {
                children.Add(Leaf(
                    EGameplayTagQueryExprOperator.Any,
                    i == falseIndex ? C : A));
            }

            var root = new GameplayTagQueryExpression
            {
                Operator = EGameplayTagQueryExprOperator.All,
                Expressions = children
            };
            bool result = new GameplayTagQuery { RootExpression = root }.Matches(Tags(A, B));
            Assert.That(result, Is.EqualTo(falseIndex < 0),
                $"liveDepth={liveDepth}, falseIndex={falseIndex}");
        }

        [Test]
        public void Query_GeneratedAst_BitmaskSpanAndRecursiveModel_AgreeForEverySubject()
        {
            const int astCount = 1000;
            ulong random = 0x4D595DF4D0F33173UL;
            GameplayTagContainer[] subjects = new GameplayTagContainer[8];
            for (int mask = 0; mask < subjects.Length; mask++)
            {
                subjects[mask] = new GameplayTagContainer();
                if ((mask & 1) != 0) subjects[mask].AddTag(A);
                if ((mask & 2) != 0) subjects[mask].AddTag(B);
                if ((mask & 4) != 0) subjects[mask].AddTag(C);
            }

            int mismatchCount = 0;
            string firstMismatch = null;
            for (int astIndex = 0; astIndex < astCount; astIndex++)
            {
                GameplayTagQueryExpression root = GenerateAst(ref random, astIndex % 4);
                var bitmaskQuery = new GameplayTagQuery { RootExpression = root };
                var spanQuery = new GameplayTagQuery { RootExpression = ForceSpanStack(root) };
                for (int mask = 0; mask < subjects.Length; mask++)
                {
                    bool expected = ReferenceEvaluate(root, mask);
                    bool bitmask = bitmaskQuery.Matches(subjects[mask]);
                    bool span = spanQuery.Matches(subjects[mask]);
                    if (bitmask != expected || span != expected)
                    {
                        mismatchCount++;
                        if (firstMismatch == null)
                        {
                            firstMismatch =
                                $"ast={astIndex}, subjectMask={mask}, expected={expected}, " +
                                $"bitmask={bitmask}, span={span}";
                        }
                    }
                }
            }

            TestContext.WriteLine(
                $"Evaluated {astCount} deterministic ASTs x 8 subjects with bitmask and span; " +
                $"mismatches={mismatchCount}; first={firstMismatch ?? "none"}");
            Assert.That(mismatchCount, Is.Zero,
                $"Three-way query mismatches across {astCount * 8} AST/subject pairs. First: {firstMismatch}. " +
                "This is a deterministic sample, not an exhaustive enumeration of all ASTs.");
        }

        [Test]
        public void Query_NestedMatchAllLeaves_BitmaskClearsStaleTrueBitsOnFalsePush()
        {
            GameplayTagQueryExpression root = All(
                All(Leaf(EGameplayTagQueryExprOperator.All, A),
                    Leaf(EGameplayTagQueryExprOperator.All, B)),
                Leaf(EGameplayTagQueryExprOperator.All, C));
            GameplayTagContainer subject = Tags(A, B);
            bool bitmask = new GameplayTagQuery { RootExpression = root }.Matches(subject);
            bool span = new GameplayTagQuery { RootExpression = ForceSpanStack(root) }.Matches(subject);
            TestContext.WriteLine($"Nested MatchAll query: bitmask={bitmask}, span={span}");
            Assert.That(bitmask, Is.False);
            Assert.That(span, Is.False);
        }

        private GameplayTagQueryExpression GenerateAst(ref ulong random, int depth)
        {
            if (depth == 0 || Next(ref random) % 4 == 0)
            {
                int count = (int)(Next(ref random) % 3);
                int first = (int)(Next(ref random) % 3);
                int second = (first + 1 + (int)(Next(ref random) % 2)) % 3;
                GameplayTag firstTag = first == 0 ? A : first == 1 ? B : C;
                GameplayTag secondTag = second == 0 ? A : second == 1 ? B : C;
                EGameplayTagQueryExprOperator op = OperatorFrom(Next(ref random));
                return count == 0 ? Leaf(op) : count == 1 ? Leaf(op, firstTag) : Leaf(op, firstTag, secondTag);
            }

            int childCount = 2 + (int)(Next(ref random) % 2);
            var children = new List<GameplayTagQueryExpression>(childCount);
            for (int i = 0; i < childCount; i++)
            {
                children.Add(GenerateAst(ref random, depth - 1));
            }

            return new GameplayTagQueryExpression
            {
                Operator = OperatorFrom(Next(ref random)),
                Expressions = children
            };
        }

        private static uint Next(ref ulong random)
        {
            random = unchecked(random * 6364136223846793005UL + 1442695040888963407UL);
            return (uint)(random >> 33);
        }

        private static EGameplayTagQueryExprOperator OperatorFrom(uint value)
        {
            switch (value % 3)
            {
                case 0: return EGameplayTagQueryExprOperator.All;
                case 1: return EGameplayTagQueryExprOperator.Any;
                default: return EGameplayTagQueryExprOperator.None;
            }
        }

        private bool ReferenceEvaluate(GameplayTagQueryExpression expression, int subjectMask)
        {
            if (expression == null) return false;
            bool hasTags = expression.Tags != null && !expression.Tags.IsEmpty;
            bool hasExpressions = expression.Expressions != null && expression.Expressions.Count > 0;
            if (hasTags)
            {
                bool any = false;
                bool all = true;
                for (int i = 0; i < expression.Tags.ExplicitTagCount; i++)
                {
                    GameplayTag tag = expression.Tags.GetExplicitTag(i);
                    int bit = tag.RuntimeIndex == A.RuntimeIndex ? 1 : tag.RuntimeIndex == B.RuntimeIndex ? 2 : 4;
                    bool held = (subjectMask & bit) != 0;
                    any |= held;
                    all &= held;
                }

                return expression.Operator == EGameplayTagQueryExprOperator.All ? all :
                    expression.Operator == EGameplayTagQueryExprOperator.Any ? any : !any;
            }

            if (hasExpressions)
            {
                bool any = false;
                bool all = true;
                foreach (GameplayTagQueryExpression child in expression.Expressions)
                {
                    bool value = ReferenceEvaluate(child, subjectMask);
                    any |= value;
                    all &= value;
                }

                return expression.Operator == EGameplayTagQueryExprOperator.All ? all :
                    expression.Operator == EGameplayTagQueryExprOperator.Any ? any : !any;
            }

            return expression.Operator != EGameplayTagQueryExprOperator.Any;
        }

        private static GameplayTagQueryExpression ForceSpanStack(GameplayTagQueryExpression root)
        {
            var children = new List<GameplayTagQueryExpression>(66) { root };
            for (int i = 0; i < 65; i++)
            {
                children.Add(Leaf(EGameplayTagQueryExprOperator.All));
            }

            return new GameplayTagQueryExpression
            {
                Operator = EGameplayTagQueryExprOperator.All,
                Expressions = children
            };
        }

        private static GameplayTagQueryExpression All(params GameplayTagQueryExpression[] children)
            => GameplayTagQueryExpression.All(children);

        private static GameplayTagQueryExpression Leaf(
            EGameplayTagQueryExprOperator op,
            params GameplayTag[] tags)
        {
            return new GameplayTagQueryExpression
            {
                Operator = op,
                Tags = Tags(tags)
            };
        }
    }
}
