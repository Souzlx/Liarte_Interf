using LIARTE.Desktop.ViewModels;

namespace LIARTE.Desktop.Tests;

/// <summary>Os nomes da base chegam enquanto a busca está aberta.</summary>
public sealed class PaletteTests
{
    [Fact]
    public void A_escolha_feita_com_as_setas_continua_quando_os_nomes_chegam()
    {
        string[] names = [];
        var ran = "";
        PaletteEntry Entry(string group, string title) => new(group, title, "", "", () => ran = title);
        var palette = new PaletteViewModel(() => [.. names.Select(name => Entry("Produtos", name)), Entry("Telas", "Início"), Entry("Telas", "Acertos"), Entry("Ações", "Atalhos")], _ => { });
        palette.ToggleCommand.Execute(null);
        palette.Move(-1);
        Assert.Equal("Atalhos", palette.Selected?.Title);

        names = ["Acetona", "Acetato de etila"];
        palette.Reload();

        Assert.Equal("Atalhos", palette.Selected?.Title);
        Assert.Single(palette.Groups.SelectMany(group => group.Entries), entry => entry.IsSelected);
        palette.RunCommand.Execute(null);
        Assert.Equal("Atalhos", ran);
    }

    [Fact]
    public void Sem_escolha_o_primeiro_resultado_e_o_mais_novo()
    {
        string[] names = [];
        PaletteEntry Entry(string group, string title) => new(group, title, "", "", () => { });
        var palette = new PaletteViewModel(() => [.. names.Select(name => Entry("Produtos", name)), Entry("Telas", "Acertos")], _ => { });
        palette.ToggleCommand.Execute(null);
        palette.Search = "ace";
        Assert.Equal("Acertos", palette.Selected?.Title);

        names = ["Acetona"];
        palette.Reload();

        Assert.Equal("Acetona", palette.Selected?.Title);
    }
}
