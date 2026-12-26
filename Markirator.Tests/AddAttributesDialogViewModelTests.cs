using Markirator.App.ViewModels.Files;
using Markirator.Core.UseCases.FileAttributes.AddFileAttributes;

namespace Markirator.Tests;

[TestFixture]
public class AddAttributesDialogViewModelTests
{
    [Test]
    public void MultipleRows_SaveDistinctAttributesAndCloseDialog()
    {
        // Arrange
        var vm = new AddAttributesDialogViewModel(3);
        vm.Attributes[0].Name = " Manual ";
        vm.Attributes[0].Value = "cat";
        vm.AddCommand.Execute(null);
        vm.Attributes[1].Name = "Manual";
        vm.Attributes[1].Value = "cat";
        vm.AddCommand.Execute(null);
        vm.Attributes[2].Name = "Rating";
        vm.Attributes[2].Value = "5";
        var closed = false;
        vm.RequestClose += (_, _) => closed = true;

        // Act
        vm.SaveCommand.Execute(null);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(vm.IsConfirmed, Is.True);
            Assert.That(closed, Is.True);
            Assert.That(vm.TitleSuffix, Is.EqualTo("to 3 selected file(s)"));
            Assert.That(vm.Result, Is.EqualTo(new[] { new NewFileAttribute("Manual", "cat"), new NewFileAttribute("Rating", "5") }));
        });
    }

    [TestCase("")]
    [TestCase("   ")]
    public void MissingName_DoesNotConfirmOrClose(string name)
    {
        // Arrange
        var vm = new AddAttributesDialogViewModel(1);
        vm.Attributes[0].Name = name;
        var closed = false;
        vm.RequestClose += (_, _) => closed = true;

        // Act
        vm.SaveCommand.Execute(null);

        // Assert
        Assert.That(vm.IsConfirmed, Is.False);
        Assert.That(closed, Is.False);
        Assert.That(vm.ErrorMessage, Does.Contain("Row 1"));
    }

    [Test]
    public void RemovingAllRows_PreventsSaving()
    {
        // Arrange
        var vm = new AddAttributesDialogViewModel(1);
        vm.RemoveCommand.Execute(vm.Attributes[0]);

        // Act
        vm.SaveCommand.Execute(null);

        // Assert
        Assert.That(vm.IsConfirmed, Is.False);
        Assert.That(vm.ErrorMessage, Does.Contain("at least one"));
    }

    [Test]
    public void EmptyValue_IsAllowedWithoutTrimmingValues()
    {
        // Arrange
        var vm = new AddAttributesDialogViewModel(1);
        vm.Attributes[0].Name = "Empty";
        vm.Attributes.Add(new AttributeInputViewModel { Name = "Text", Value = " text " });

        // Act
        vm.SaveCommand.Execute(null);

        // Assert
        Assert.That(vm.IsConfirmed, Is.True);
        Assert.That(vm.Result.Select(x => x.Value), Is.EqualTo(new[] { "", " text " }));
    }

    [Test]
    public void Cancel_ClosesWithoutConfirming()
    {
        // Arrange
        var vm = new AddAttributesDialogViewModel(1);
        vm.Attributes[0].Name = "Tag";
        var closed = false;
        vm.RequestClose += (_, _) => closed = true;

        // Act
        vm.CancelCommand.Execute(null);

        // Assert
        Assert.That(closed, Is.True);
        Assert.That(vm.IsConfirmed, Is.False);
        Assert.That(vm.Result, Is.Empty);
    }
}
