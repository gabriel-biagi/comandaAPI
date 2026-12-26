using System.Text.Json;
using Jint;

namespace comandaAPI.Tests.PrintingTests;

/// <summary>
/// Runs the real wwwroot/impressao.js, so these tests cover the text that reaches the printer.
/// </summary>
public class ComandaTextTests
{
    private const int Columns = 32;

    private static readonly string Script =
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "impressao.js"));

    private static Dictionary<string, object> Pedido(string item, string tamanho = "", params string[] acompanhamentos) =>
        new() { ["item"] = item, ["tamanho"] = tamanho, ["acompanhamentos"] = acompanhamentos };

    private static Dictionary<string, object> Comanda(params Dictionary<string, object>[] pedidos) =>
        new()
        {
            ["nome"] = "Maria",
            ["pedidos"] = pedidos,
            ["valor"] = "25,00",
            ["formaDePagamento"] = "Pix",
            ["endereço"] = "Rua X, 10"
        };

    private static string Run(string function, Dictionary<string, object> comanda) =>
        new Engine()
            .Execute(Script)
            .Evaluate($"JSON.stringify({function}({JsonSerializer.Serialize(comanda)}))")
            .AsString();

    private static string[] Print(Dictionary<string, object> comanda) =>
        JsonSerializer.Deserialize<string>(Run("gerarComanda", comanda))!.Split('\n');

    private static string[] Pending(Dictionary<string, object> comanda) =>
        JsonSerializer.Deserialize<string[]>(Run("listarPendencias", comanda))!;

    [Fact]
    public void ShortComanda_MustKeepTheLayoutAlreadyUsedInTheStore()
    {
        var text = string.Join('\n', Print(Comanda(
            Pedido("Copo", "500ml", "Granola", "Morango"),
            Pedido("Marmita"))));

        Assert.Equal(
            """
            ================================
                    PEDIDO / COMANDA        
            ================================
            Cliente: Maria
            --------------------------------
            Copo (500ml)
              - Granola
              - Morango
            --------------------------------
            Marmita
            --------------------------------
            TOTAL:                  R$ 25,00
            Pagamento: Pix
            --------------------------------
            Endereco:
            Rua X, 10
            ================================



            """.ReplaceLineEndings("\n") + "\n", text);
    }

    [Fact]
    public void LongTexts_MustWrapBetweenWordsWithoutLosingAnything()
    {
        var comanda = Comanda(Pedido(
            "Açaí com paçoca e leite ninho", "500ml", "Leite condensado sem lactose à parte"));
        comanda["nome"] = "Maria Aparecida dos Santos Oliveira";
        comanda["formaDePagamento"] = "Metade no Pix e metade em dinheiro";
        comanda["endereço"] = "Rua das Palmeiras Imperiais, nº 1250, apto 32, bloco B, Jardim das Flores";

        var lines = Print(comanda);

        Assert.All(lines, line => Assert.True(line.Length <= Columns, line));
        Assert.Equal(
            [
                "Cliente: Maria Aparecida dos",
                "Santos Oliveira",
                "--------------------------------",
                "Acai com pacoca e leite ninho",
                "(500ml)",
                "  - Leite condensado sem lactose",
                "    a parte",
                "--------------------------------",
                "TOTAL:                  R$ 25,00",
                "Pagamento: Metade no Pix e",
                "metade em dinheiro",
                "--------------------------------",
                "Endereco:",
                "Rua das Palmeiras Imperiais, no",
                "1250, apto 32, bloco B, Jardim",
                "das Flores"
            ],
            lines[3..19]);
    }

    [Fact]
    public void WordLongerThanTheLine_MustContinueOnTheNextLine()
    {
        var lines = Print(Comanda(Pedido(new string('a', 40), "", new string('b', 30))));

        Assert.Equal(
            [new string('a', 32), new string('a', 8), "  - " + new string('b', 28), "    bb"],
            lines[5..9]);
    }

    [Theory]
    [InlineData("25,00", "TOTAL:                  R$ 25,00")]
    [InlineData("R$ 25,00", "TOTAL:                  R$ 25,00")]
    [InlineData("r$25,00", "TOTAL:                  R$ 25,00")]
    [InlineData("Não Informado", "TOTAL:")]
    [InlineData("R$", "TOTAL:")]
    [InlineData("", "TOTAL:")]
    public void Total_MustShowTheCurrencyOnceOrStayBlank(string valor, string expected)
    {
        var comanda = Comanda(Pedido("Copo"));
        comanda["valor"] = valor;

        Assert.Contains(expected, Print(comanda));
    }

    [Theory]
    [InlineData("nº 10 e 2ª casa", "no 10 e 2a casa")]
    [InlineData("n° 10", "no 10")]
    [InlineData("“Casa” – d’água…", "\"Casa\" - d'agua...")]
    [InlineData("1½ litro", "1 1/2 litro")]
    [InlineData("Morango 🍓 com ❤️ granola", "Morango com granola")]
    [InlineData("Linha 1\nLinha 2", "Linha 1\nLinha 2")]
    public void Symbols_MustReachThePrinterAsAscii(string typed, string expected)
    {
        var comanda = Comanda(Pedido("Copo"));
        comanda["endereço"] = typed;

        var text = string.Join('\n', Print(comanda));

        Assert.All(text, character => Assert.True(char.IsAscii(character), character.ToString()));
        Assert.Contains($"Endereco:\n{expected}\n====", text);
    }

    [Fact]
    public void MissingData_MustPrintBlankAndLeaveRoomForTheItem()
    {
        var comanda = Comanda(Pedido("Não Informado", "500ml", "Granola"));
        comanda["nome"] = "Não Informado";
        comanda["formaDePagamento"] = "";
        comanda["endereço"] = "Não Informado";

        var lines = Print(comanda);

        Assert.DoesNotContain(lines, line => line.Contains("Informado", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Cliente:", lines);
        Assert.Contains("Item: ________ (500ml)", lines);
        Assert.Contains("  - Granola", lines);
        Assert.Contains("Pagamento:", lines);
    }

    [Fact]
    public void CompleteComanda_MustNotHavePendingData() =>
        Assert.Empty(Pending(Comanda(Pedido("Copo"))));

    [Fact]
    public void MissingData_MustBeListedForConfirmation()
    {
        var comanda = Comanda(Pedido("Copo"), Pedido("Não Informado", "500ml", "Granola", "🍓"));
        comanda["nome"] = "";
        comanda["valor"] = "Não Informado";
        comanda["formaDePagamento"] = "Não Informado";
        comanda["endereço"] = "";

        Assert.Equal(
            [
                "Nome do cliente não informado",
                "Pedido 2 sem o nome do item",
                "Pedido 2: o acompanhamento \"🍓\" não pode ser impresso",
                "Preço não informado",
                "Forma de pagamento não informada",
                "Endereço não informado"
            ],
            Pending(comanda));
    }

    [Fact]
    public void HasOrder_MustIgnoreEmptyOrders()
    {
        Assert.Equal("false", Run("temPedido", []));
        Assert.Equal("false", Run("temPedido", Comanda()));
        Assert.Equal("false", Run("temPedido", Comanda(Pedido(""), Pedido("Não Informado", "Não Informado"))));
        Assert.Equal("true", Run("temPedido", Comanda(Pedido(""), Pedido("", "", "Granola"))));
    }
}
