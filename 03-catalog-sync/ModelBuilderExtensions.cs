using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Project.Infrastructure.Extensions;

public static class ModelBuilderExtensions
{
    /// <summary>
    /// Adds one condition to every entity that implements the interface, for example "not deleted".
    /// A new entity gets it as soon as it implements the interface, so nobody can forget it.
    /// </summary>
    public static void ApplyGlobalFilters<TInterface>(
        this ModelBuilder modelBuilder,
        Expression<Func<TInterface, bool>> expression)
    {
        var entities = modelBuilder.Model
            .GetEntityTypes()
            .Where(e => e.BaseType == null && e.ClrType.GetInterface(typeof(TInterface).Name) != null)
            .Select(e => e.ClrType);

        foreach (var entity in entities)
        {
            // The condition is written for the interface, but EF Core needs it for the entity itself.
            var parameter = Expression.Parameter(entity);
            var body = ReplacingExpressionVisitor.Replace(expression.Parameters.Single(), parameter, expression.Body);

            modelBuilder.Entity(entity).HasQueryFilter(Expression.Lambda(body, parameter));
        }
    }
}
