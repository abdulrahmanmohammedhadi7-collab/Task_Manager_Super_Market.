using System.Reflection;
using API.Controllers;
using Application.Common.Models;
using Domain.Entities;
using FluentAssertions;
using FluentValidation;
using Inferastructure.Data;
using MediatR;
using NetArchTest.Rules;

namespace Architecture.Tests;

public class CleanArchitectureTests
{
    private static readonly Assembly DomainAssembly = typeof(Order).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(Result<>).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(AppDbContext).Assembly;
    private static readonly Assembly ApiAssembly = typeof(BaseApiController).Assembly;

    private const string DomainNamespace = "Domain";
    private const string ApplicationNamespace = "Application";
    private const string InfrastructureNamespace = "Inferastructure";
    private const string ApiNamespace = "API";

    // يفحص أن طبقة Domain مستقلة تماماً ولا تعتمد على أي طبقة أخرى أو EF Core
    [Fact]
    public void Domain_ShouldNotHaveDependencyOnOtherLayers()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                ApplicationNamespace,
                InfrastructureNamespace,
                ApiNamespace,
                "Microsoft.EntityFrameworkCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Domain يجب أن تبقى نقية! المخالفات: {FormatFailingTypes(result)}");
    }

    // يفحص أن طبقة Application لا تعتمد على Inferastructure أو API أو EF Core
    [Fact]
    public void Application_ShouldNotHaveDependencyOnInfrastructureOrApiOrEfCore()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                InfrastructureNamespace,
                ApiNamespace,
                "Microsoft.EntityFrameworkCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Application لا يجب أن تعتمد على Infrastructure/API! المخالفات: {FormatFailingTypes(result)}");
    }

    // يفحص أن طبقة Inferastructure لا تعتمد على طبقة API
    [Fact]
    public void Infrastructure_ShouldNotHaveDependencyOnApi()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOn(ApiNamespace)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Inferastructure لا يجب أن تعتمد على API! المخالفات: {FormatFailingTypes(result)}");
    }

    // يفحص أن جميع الـ Handlers في Application تطبق IRequestHandler وتنتهي أسماؤها بـ Handler
    [Fact]
    public void Handlers_ShouldHaveNameEndingWithHandler()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .That()
            .ImplementInterface(typeof(IRequestHandler<,>))
            .Should()
            .HaveNameEndingWith("Handler")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"كل Handlers يجب أن تنتهي بـ Handler! المخالفات: {FormatFailingTypes(result)}");
    }

    // يفحص أن جميع الـ Validators ترث من AbstractValidator وتنتهي أسماؤها بـ Validator
    [Fact]
    public void Validators_ShouldHaveNameEndingWithValidator()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .That()
            .Inherit(typeof(AbstractValidator<>))
            .Should()
            .HaveNameEndingWith("Validator")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"كل Validators يجب أن تنتهي بـ Validator! المخالفات: {FormatFailingTypes(result)}");
    }

    // يفحص أن جميع الكنترولرات في API (عدا BaseApiController) ترث من BaseApiController
    [Fact]
    public void Controllers_ShouldInheritFromBaseApiController()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That()
            .HaveNameEndingWith("Controller")
            .And()
            .AreNotAbstract()
            .Should()
            .Inherit(typeof(BaseApiController))
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"كل الكنترولرات يجب أن ترث من BaseApiController! المخالفات: {FormatFailingTypes(result)}");
    }
    // يفحص أن طبقة Application لا تعتمد على ASP.NET Core (لا HttpContext ولا IActionResult)
    [Fact]
    public void Application_ShouldNotHaveDependencyOnAspNetCore()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Application لا يجب أن تعتمد على AspNetCore! المخالفات: {FormatFailingTypes(result)}");
    }

  
    private static string FormatFailingTypes(TestResult result) =>
        result.FailingTypeNames is null ? "لا يوجد" : string.Join(", ", result.FailingTypeNames);
}