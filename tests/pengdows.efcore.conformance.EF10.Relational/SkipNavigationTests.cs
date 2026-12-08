using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class SkipNavigationTests
{
    [Fact]
    [BehavioralCoverage("EF10-FEAT-SKIP-NAVIGATION-ASYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.ReferenceCollectionBuilder.UsingEntity", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.Include", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync")]
    public async Task ManyToMany_LoadsBothSidesAndFiltersThroughTheJoinAsync()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var suffix = Guid.NewGuid().ToString("N");
        var algebra = new M2MCourse { Id = Guid.NewGuid(), Title = $"Algebra {suffix}" };
        var biology = new M2MCourse { Id = Guid.NewGuid(), Title = $"Biology {suffix}" };
        var ada = new M2MStudent { Id = Guid.NewGuid(), Name = $"Ada {suffix}" };
        var grace = new M2MStudent { Id = Guid.NewGuid(), Name = $"Grace {suffix}" };
        ada.Courses.Add(algebra);
        ada.Courses.Add(biology);
        grace.Courses.Add(biology);

        await using (var writer = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(writer, TestContext.Current.CancellationToken);
            writer.M2MStudents.AddRange(ada, grace);
            await writer.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reader = ProviderTestRuntime.CreateContext();
        var withCourses = await reader.M2MStudents
            .Include(student => student.Courses)
            .SingleAsync(student => student.Id == ada.Id, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { algebra.Title, biology.Title }.Order(), withCourses.Courses.Select(c => c.Title).Order());

        var enrolled = await reader.M2MStudents
            .Where(student => student.Courses.Any(course => course.Title == biology.Title))
            .Select(student => student.Name)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(new[] { ada.Name, grace.Name }.Order(), enrolled.Order());

        var students = await reader.M2MCourses
            .Include(course => course.Students)
            .SingleAsync(course => course.Id == biology.Id, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { ada.Name, grace.Name }.Order(), students.Students.Select(s => s.Name).Order());
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-SKIP-NAVIGATION-REMOVE-SYNC", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.Include", "System.Linq.Queryable.Single")]
    public async Task ManyToMany_RemovingALinkDeletesOnlyThatJoinRow()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var suffix = Guid.NewGuid().ToString("N");
        var physics = new M2MCourse { Id = Guid.NewGuid(), Title = $"Physics {suffix}" };
        var chemistry = new M2MCourse { Id = Guid.NewGuid(), Title = $"Chemistry {suffix}" };
        var student = new M2MStudent { Id = Guid.NewGuid(), Name = $"Linus {suffix}" };
        student.Courses.Add(physics);
        student.Courses.Add(chemistry);

        using (var writer = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(writer, TestContext.Current.CancellationToken);
            writer.M2MStudents.Add(student);
            writer.SaveChanges();
        }

        using (var editor = ProviderTestRuntime.CreateContext())
        {
            var loaded = editor.M2MStudents.Include(s => s.Courses).Single(s => s.Id == student.Id);
            loaded.Courses.Remove(loaded.Courses.Single(c => c.Id == physics.Id));
            editor.SaveChanges();
        }

        using var reader = ProviderTestRuntime.CreateContext();
        var remaining = reader.M2MStudents.Include(s => s.Courses).Single(s => s.Id == student.Id);
        Assert.Equal(chemistry.Id, Assert.Single(remaining.Courses).Id);
        Assert.Equal(physics.Title, reader.M2MCourses.Single(c => c.Id == physics.Id).Title);
    }
}
