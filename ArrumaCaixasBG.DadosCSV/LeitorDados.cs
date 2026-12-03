using System.Globalization;
using System.Text;
using ArrumaCaixasBG.Dominio;
using CsvHelper;
using CsvHelper.Configuration;

namespace ArrumaCaixasBG.DadosCSV;

/// <summary>Resultado de ler um arquivo: o que foi lido, os problemas que impedem o uso (erros) e o que merece conferência (avisos).</summary>
public sealed record ResultadoLeitura<T>(IReadOnlyList<T> Itens, IReadOnlyList<string> Erros, IReadOnlyList<string> Avisos)
{
    public bool Valido => Erros.Count == 0;
}

/// <summary>Erro de leitura com mensagens já escritas para o usuário.</summary>
public sealed class DadosCsvException : Exception
{
    public string Arquivo { get; }
    public IReadOnlyList<string> Problemas { get; }

    public DadosCsvException(string arquivo, IReadOnlyList<string> problemas)
        : base($"{arquivo}: {string.Join(" ", problemas)}")
    {
        Arquivo = arquivo;
        Problemas = problemas;
    }
}

/// <summary>
/// Lê os CSV de prateleiras e caixas de forma tolerante (separador, acentos e decimais variados)
/// e explica em português o que está errado, com a linha e a coluna.
/// </summary>
public static class LeitorDados
{
    private const int MaximoProblemas = 15;

    private static readonly string[] ColunasPrateleira = { "Nome", "Altura", "Largura", "Profundidade" };
    private static readonly string[] ColunasCaixa = { "Nome", "Comprimento", "Largura", "Altura" };

    public static ResultadoLeitura<Prateleira> LerPrateleiras(byte[] bytes)
    {
        var problemas = new Problemas();
        var tabela = LerTabela(bytes, ColunasPrateleira, new[] { "Ordem" }, problemas);
        var itens = new List<Prateleira>();
        if (tabela is not null)
        {
            var nomes = new Dictionary<string, int>(StringComparer.CurrentCultureIgnoreCase);
            foreach (var linha in tabela.Linhas)
            {
                var nome = linha.Texto("Nome");
                var rotulo = Rotulo(linha, nome);
                if (nome.Length == 0)
                {
                    problemas.Erro($"Linha {linha.Numero}: o nome da prateleira está vazio.");
                    continue;
                }
                if (!Repetido(nomes, nome, linha.Numero, "prateleira", problemas))
                    continue;

                if (linha.FaltamVarias(rotulo, problemas, "Altura", "Largura", "Profundidade"))
                    continue;
                var altura = linha.Medida("Altura", rotulo, problemas);
                var largura = linha.Medida("Largura", rotulo, problemas);
                var profundidade = linha.Medida("Profundidade", rotulo, problemas);
                var ordem = 0;
                var textoOrdem = linha.Texto("Ordem");
                if (textoOrdem.Length > 0 && !int.TryParse(textoOrdem, NumberStyles.Integer, CultureInfo.InvariantCulture, out ordem))
                    problemas.Aviso($"Linha {linha.Numero} ({nome}): a coluna \"Ordem\" tem \"{textoOrdem}\", que não é um número inteiro; foi usado 0.");

                if (altura is null || largura is null || profundidade is null)
                    continue;
                itens.Add(new Prateleira
                {
                    Nome = nome,
                    Altura = altura.Value,
                    Largura = largura.Value,
                    Profundidade = profundidade.Value,
                    Ordem = ordem == 0 ? 5000 : ordem
                });
            }
            if (itens.Count == 0 && problemas.QuantidadeErros == 0)
                problemas.Erro("O arquivo tem só o cabeçalho, sem nenhuma prateleira.");
            ConferirUnidade(itens.Select(p => new[] { p.Altura, p.Largura, p.Profundidade }), "prateleiras", 100m, problemas);
        }
        return problemas.Resultado(itens);
    }

    public static ResultadoLeitura<Caixa> LerCaixas(byte[] bytes)
    {
        var problemas = new Problemas();
        var tabela = LerTabela(bytes, ColunasCaixa, new[] { "Peso" }, problemas);
        var itens = new List<Caixa>();
        if (tabela is not null)
        {
            var nomes = new Dictionary<string, int>(StringComparer.CurrentCultureIgnoreCase);
            foreach (var linha in tabela.Linhas)
            {
                var nome = linha.Texto("Nome");
                var rotulo = Rotulo(linha, nome);
                if (nome.Length == 0)
                {
                    problemas.Erro($"Linha {linha.Numero}: o nome da caixa está vazio.");
                    continue;
                }
                if (!Repetido(nomes, nome, linha.Numero, "caixa", problemas))
                    continue;

                if (linha.FaltamVarias(rotulo, problemas, "Comprimento", "Largura", "Altura"))
                    continue;
                var comprimento = linha.Medida("Comprimento", rotulo, problemas);
                var largura = linha.Medida("Largura", rotulo, problemas);
                var altura = linha.Medida("Altura", rotulo, problemas);
                decimal peso = 0;
                var textoPeso = linha.Texto("Peso");
                if (textoPeso.Length > 0 && !TentaNumero(textoPeso, out peso))
                {
                    problemas.Aviso($"Linha {linha.Numero} ({nome}): o peso \"{textoPeso}\" não é um número; foi usado 0.");
                    peso = 0;
                }

                if (comprimento is null || largura is null || altura is null)
                    continue;
                itens.Add(new Caixa
                {
                    Nome = nome,
                    Comprimento = comprimento.Value,
                    Largura = largura.Value,
                    Altura = altura.Value,
                    Peso = peso
                });
            }
            if (itens.Count == 0 && problemas.QuantidadeErros == 0)
                problemas.Erro("O arquivo tem só o cabeçalho, sem nenhuma caixa.");
            ConferirUnidade(itens.Select(c => new[] { c.Comprimento, c.Largura, c.Altura }), "caixas", 50m, problemas);
        }
        return problemas.Resultado(itens);
    }

    /// <summary>Avisos que só aparecem olhando os dois arquivos juntos (ex.: caixa que não cabe em nenhuma prateleira).</summary>
    public static IReadOnlyList<string> ConferirConjunto(IEnumerable<Prateleira> prateleiras, IEnumerable<Caixa> caixas)
    {
        var avisos = new List<string>();
        var lista = prateleiras.Select(p => Ordenadas(p.Altura, p.Largura, p.Profundidade)).ToList();
        if (lista.Count == 0)
            return avisos;

        // Com as 6 rotações, uma caixa cabe se suas medidas em ordem crescente couberem nas da prateleira em ordem crescente.
        var naoCabem = caixas
            .Where(c =>
            {
                var m = Ordenadas(c.Altura, c.Largura, c.Comprimento);
                return !lista.Any(p => m[0] <= p[0] && m[1] <= p[1] && m[2] <= p[2]);
            })
            .Select(c => c.Nome)
            .ToList();
        if (naoCabem.Count > 0)
        {
            var exemplos = string.Join(", ", naoCabem.Take(5).Select(n => $"\"{n}\""));
            var mais = naoCabem.Count > 5 ? $" e mais {naoCabem.Count - 5}" : "";
            avisos.Add($"{naoCabem.Count} caixa(s) não cabem em nenhuma prateleira, nem girando: {exemplos}{mais}. Elas ficarão sem prateleira.");
        }
        return avisos;
    }

    // ---------------------------------------------------------------------------------------------------

    private sealed class Problemas
    {
        private readonly List<string> erros = new();
        private readonly List<string> avisos = new();
        private int errosOmitidos;

        public int QuantidadeErros => erros.Count + errosOmitidos;

        public void Erro(string texto)
        {
            if (erros.Count < MaximoProblemas)
                erros.Add(texto);
            else
                errosOmitidos++;
        }

        public void Aviso(string texto)
        {
            if (avisos.Count < MaximoProblemas)
                avisos.Add(texto);
        }

        public ResultadoLeitura<T> Resultado<T>(List<T> itens)
        {
            var e = erros.ToList();
            if (errosOmitidos > 0)
                e.Add($"... e mais {errosOmitidos} problema(s) parecidos. Corrija os acima e tente de novo.");
            return new ResultadoLeitura<T>(itens, e, avisos);
        }
    }

    private sealed class Linha
    {
        private readonly Dictionary<string, int> colunas;
        private readonly string[] campos;

        public int Numero { get; }

        public Linha(int numero, string[] campos, Dictionary<string, int> colunas)
        {
            Numero = numero;
            this.campos = campos;
            this.colunas = colunas;
        }

        public string Texto(string coluna) =>
            colunas.TryGetValue(coluna, out var i) && i < campos.Length ? campos[i].Trim() : string.Empty;

        /// <summary>Se duas ou mais medidas da linha estão vazias, registra um único erro (linha cortada, aspas abertas etc.).</summary>
        public bool FaltamVarias(string rotulo, Problemas problemas, params string[] colunasMedida)
        {
            var vazias = colunasMedida.Where(c => Texto(c).Length == 0).ToList();
            if (vazias.Count < 2)
                return false;
            problemas.Erro($"Linha {Numero}{rotulo}: faltam valores nas colunas {string.Join(", ", vazias.Select(c => $"\"{c}\""))}. Confira se a linha está completa e se os separadores estão certos.");
            return true;
        }

        /// <summary>Lê uma medida em mm; se faltar, não for número ou não for positiva, registra o erro e devolve nulo.</summary>
        public decimal? Medida(string coluna, string rotulo, Problemas problemas)
        {
            var texto = Texto(coluna);
            if (texto.Length == 0)
            {
                problemas.Erro($"Linha {Numero}{rotulo}: a coluna \"{coluna}\" está vazia.");
                return null;
            }
            if (!TentaNumero(texto, out var valor))
            {
                problemas.Erro($"Linha {Numero}{rotulo}: a coluna \"{coluna}\" tem \"{texto}\", que não é um número.");
                return null;
            }
            if (valor <= 0)
            {
                problemas.Erro($"Linha {Numero}{rotulo}: a coluna \"{coluna}\" precisa ser maior que zero (está {valor}).");
                return null;
            }
            return valor;
        }
    }

    private sealed class Tabela
    {
        public required List<Linha> Linhas { get; init; }
    }

    private static string Rotulo(Linha linha, string nome) => nome.Length > 0 ? $" ({nome})" : string.Empty;

    private static bool Repetido(Dictionary<string, int> nomes, string nome, int linha, string tipo, Problemas problemas)
    {
        if (nomes.TryGetValue(nome, out var primeira))
        {
            problemas.Erro($"Linha {linha}: já existe uma {tipo} chamada \"{nome}\" (linha {primeira}). Cada nome precisa ser único.");
            return false;
        }
        nomes[nome] = linha;
        return true;
    }

    private static decimal[] Ordenadas(decimal a, decimal b, decimal c)
    {
        var v = new[] { a, b, c };
        Array.Sort(v);
        return v;
    }

    private static void ConferirUnidade(IEnumerable<decimal[]> medidas, string itens, decimal limitePequeno, Problemas problemas)
    {
        var lista = medidas.ToList();
        if (lista.Count == 0)
            return;
        var pequenas = lista.Count(m => m.Max() < limitePequeno);
        if (pequenas * 2 > lista.Count)
            problemas.Aviso($"A maioria das {itens} tem todas as medidas abaixo de {limitePequeno:0} mm. Confira se as medidas estão em milímetros (e não em centímetros).");
        var grandes = lista.Count(m => m.Max() > 5000m);
        if (grandes > 0)
            problemas.Aviso($"{grandes} das {itens} têm medida acima de 5.000 mm (5 metros). Confira se as medidas estão em milímetros.");
    }

    // ---- leitura do texto ----------------------------------------------------------------------------

    private static Tabela? LerTabela(byte[] bytes, string[] obrigatorias, string[] opcionais, Problemas problemas)
    {
        if (bytes.Length == 0 || bytes.All(b => b is (byte)' ' or (byte)'\r' or (byte)'\n' or (byte)'\t'))
        {
            problemas.Erro("O arquivo está vazio ou não foi escolhido.");
            return null;
        }

        var tipo = TipoDoArquivo(bytes);
        if (tipo is not null)
        {
            problemas.Erro(tipo);
            return null;
        }

        var texto = Decodificar(bytes, problemas);
        var delimitador = DetectarDelimitador(texto, problemas);

        List<string[]> linhasBrutas;
        var numeros = new List<int>();
        try
        {
            linhasBrutas = new List<string[]>();
            using var leitor = new StringReader(texto);
            using var csv = new CsvReader(leitor, new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                Delimiter = delimitador,
                HasHeaderRecord = false,
                BadDataFound = null,
                MissingFieldFound = null,
                IgnoreBlankLines = true
            });
            while (csv.Read())
            {
                var registro = csv.Parser.Record ?? Array.Empty<string>();
                if (registro.All(c => string.IsNullOrWhiteSpace(c)))
                    continue;
                linhasBrutas.Add(registro);
                numeros.Add(csv.Parser.Row);
            }
        }
        catch (Exception ex)
        {
            problemas.Erro($"Não foi possível interpretar o arquivo como CSV ({ex.Message}). Confira se há aspas abertas sem fechar.");
            return null;
        }

        if (linhasBrutas.Count == 0)
        {
            problemas.Erro("O arquivo está vazio.");
            return null;
        }

        // Cabeçalho: o nome das colunas, sem diferenciar maiúsculas, acentos e espaços.
        var cabecalho = linhasBrutas[0].Select(Normaliza).ToArray();
        var colunas = new Dictionary<string, int>();
        foreach (var nome in obrigatorias.Concat(opcionais))
        {
            var i = Array.IndexOf(cabecalho, Normaliza(nome));
            if (i >= 0)
                colunas[nome] = i;
        }
        var faltando = obrigatorias.Where(n => !colunas.ContainsKey(n)).ToList();
        if (faltando.Count > 0)
        {
            var encontradas = linhasBrutas[0].Select(c => c.Trim()).Where(c => c.Length > 0).ToList();
            var achou = encontradas.Count > 0 ? string.Join(", ", encontradas.Select(c => $"\"{c}\"")) : "nenhuma";
            var dica = colunas.Count == 0
                ? " A primeira linha do arquivo precisa ser o cabeçalho, com os nomes das colunas."
                : string.Empty;
            problemas.Erro($"Faltam as colunas {string.Join(", ", faltando.Select(f => $"\"{f}\""))}. Colunas encontradas: {achou}.{dica} " +
                           $"O cabeçalho esperado é: {string.Join(";", obrigatorias.Concat(opcionais))}.");
            return null;
        }

        var linhas = new List<Linha>();
        for (var i = 1; i < linhasBrutas.Count; i++)
            linhas.Add(new Linha(numeros[i], linhasBrutas[i], colunas));
        return new Tabela { Linhas = linhas };
    }

    /// <summary>Reconhece arquivos que não são texto, para explicar o que fazer em vez de mostrar caracteres estranhos.</summary>
    private static string? TipoDoArquivo(byte[] b)
    {
        if (b.Length >= 4 && b[0] == 'P' && b[1] == 'K' && b[2] == 3 && b[3] == 4)
            return "Este arquivo parece uma planilha do Excel (.xlsx). No Excel, use Arquivo > Salvar como > \"CSV (delimitado por vírgulas)\" ou \"CSV UTF-8\" e escolha o arquivo salvo.";
        if (b.Length >= 4 && b[0] == '%' && b[1] == 'P' && b[2] == 'D' && b[3] == 'F')
            return "Este arquivo é um PDF. Escolha um arquivo CSV (texto com colunas separadas por ponto e vírgula).";
        if (b.Length >= 8 && b[0] == 0xD0 && b[1] == 0xCF && b[2] == 0x11 && b[3] == 0xE0)
            return "Este arquivo parece uma planilha antiga do Excel (.xls). No Excel, use Arquivo > Salvar como > CSV e escolha o arquivo salvo.";
        var inicio = b.Take(2000).ToArray();
        if (inicio.Contains((byte)0))
            return "Este arquivo não é um texto simples. Escolha um arquivo CSV (salve a planilha como CSV).";
        var primeiro = inicio.FirstOrDefault(x => x is not ((byte)' ' or (byte)'\r' or (byte)'\n' or (byte)'\t' or 0xEF or 0xBB or 0xBF));
        if (primeiro is (byte)'{' or (byte)'[')
            return "Este arquivo parece um JSON (como os gravados pelo botão \"Gravar arquivo\"). Para ver uma organização gravada, use a tela Visualizar; aqui é preciso um CSV.";
        return null;
    }

    private static string Decodificar(byte[] bytes, Problemas problemas)
    {
        string texto;
        try
        {
            texto = new UTF8Encoding(false, true).GetString(bytes);
        }
        catch (ArgumentException)
        {
            // Excel no Windows costuma salvar CSV em ANSI; Latin1 cobre os acentos do português.
            texto = Encoding.Latin1.GetString(bytes);
            problemas.Aviso("O arquivo não estava em UTF-8 (provavelmente foi salvo pelo Excel). Os acentos foram lidos como ANSI; confira os nomes. Para evitar isso, salve como \"CSV UTF-8\".");
        }
        return texto.TrimStart('﻿');
    }

    private static string DetectarDelimitador(string texto, Problemas problemas)
    {
        var primeira = texto.Split('\n').Select(l => l.TrimEnd('\r')).FirstOrDefault(l => l.Trim().Length > 0) ?? string.Empty;
        var candidatos = new[] { ";", ",", "\t" };
        var contagens = candidatos.Select(c => primeira.Count(ch => ch == c[0])).ToArray();
        var melhor = Array.IndexOf(contagens, contagens.Max());
        if (contagens[melhor] == 0)
            return ";";
        var escolhido = candidatos[melhor];
        if (escolhido != ";")
        {
            var nome = escolhido == "," ? "vírgula (,)" : "tabulação";
            problemas.Aviso($"O separador das colunas é {nome}; o padrão é ponto e vírgula (;). O arquivo foi lido assim mesmo.");
        }
        return escolhido;
    }

    private static string Normaliza(string texto)
    {
        var d = texto.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var c in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || char.IsWhiteSpace(c) || c == '_')
                continue;
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    /// <summary>
    /// Aceita 12,5 / 12.5 / 1.234,5 / 1,234.5. Um ponto sozinho é decimal (27.5 = 27,5),
    /// exceto no padrão de milhar 1.234 ou 1.234.567.
    /// </summary>
    internal static bool TentaNumero(string texto, out decimal valor)
    {
        valor = 0;
        var t = texto.Trim().Replace(" ", "").Replace(" ", "");
        if (t.Length == 0)
            return false;

        var virgula = t.LastIndexOf(',');
        var ponto = t.LastIndexOf('.');
        if (virgula >= 0 && ponto >= 0)
        {
            // O último símbolo é o decimal; o outro é separador de milhar.
            t = virgula > ponto
                ? t.Replace(".", "").Replace(',', '.')
                : t.Replace(",", "");
        }
        else if (virgula >= 0)
        {
            t = t.Replace(',', '.');
        }
        else if (ponto >= 0 && System.Text.RegularExpressions.Regex.IsMatch(t, @"^\d{1,3}(\.\d{3})+$"))
        {
            t = t.Replace(".", "");
        }
        return decimal.TryParse(t, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valor);
    }
}
