using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Domain;

/// <content>Duas listas na mesma pergunta, variação de cada período e exclusão de combinações.</content>
public sealed partial class QuestionReader
{
    private sealed partial class Reading
    {
        private const string NoCrossedChange = "Com duas listas, mostro valores de um período, não variações.";

        /// <summary>Quantas linhas uma tabela mostra antes de somar o restante.</summary>
        private const int TableRows = 10;

        private readonly List<List<Mention>> _except = [];
        private List<Measure> _also = [];
        private Dimension? _across;
        private Turn _turn;

        /// <summary>"Cruzado com porto": a outra lista é a da pergunta anterior.</summary>
        private bool _crosses;

        /// <summary>A pergunta quer os primeiros em cada item da outra lista, e não a tabela inteira.</summary>
        private bool _leads;

        /// <summary>"O principal país", e não "os principais países".</summary>
        private bool _single;

        private static bool Lists(QuestionKind kind) =>
            kind is QuestionKind.Ranking or QuestionKind.Count or QuestionKind.Comparison or QuestionKind.Turnover or QuestionKind.Steps or QuestionKind.Cross or QuestionKind.Leaders;

        /// <summary>"De um mês para o outro" é "a cada mês".</summary>
        private void JoinSteps()
        {
            for (var index = 0; index + 3 < Tokens.Count; index++)
            {
                if (Tokens[index].Key != "um" || Tokens[index + 1].Key is not ("mes" or "ano" or "trimestre" or "semestre") || Tokens[index + 2].Key is not ("para" or "pra" or "pro" or "a" or "ao"))
                {
                    continue;
                }

                var other = Tokens[index + 3].Key == "o" ? index + 4 : index + 3;
                if (other < Tokens.Count && Tokens[other].Key is "outro" or "seguinte")
                {
                    Tokens[index] = Tokens[index] with { Key = "cada" };
                    Tokens.RemoveRange(index + 2, other - index - 1);
                }
            }
        }

        /// <summary>
        /// O que listar. Com duas listas, a segunda fica em <see cref="_across"/>: responder só uma delas esconderia
        /// metade do pedido.
        /// </summary>
        private Dimension? ReadLists(bool orders)
        {
            for (var index = Tokens.Count - 1; index >= 0; index--)
            {
                if (!_used[index] && NamesValue(index))
                {
                    Use(index, index + 1);
                }
            }

            var open = Enumerable.Range(0, Tokens.Count).Where(index => !_used[index] && Words.Dimensions.ContainsKey(Tokens[index].Key)).ToArray();
            var crosses = Take(Words.Crosses);
            var marked = open.Where(index => Marks(index) || (crosses && index > 0)).ToArray();
            var places = open.Select(index => Tokens[index].Key).ToArray();
            if (_isMunicipal && places.Any(word => word is "porto" or "portos" or "aeroporto" or "aeroportos" or "urf" or "urfs" or "alfandega" or "alfandegas"))
            {
                throw new NotUnderstoodException("A base por município não diz o porto.");
            }

            var what = Contains("o", "que") && _codes.Count == 0 && marked.Length > 0 && open.Length == marked.Length && !Any(Words.Growth) && !Any(Words.Decline);
            var alone = ReadDimension(orders);
            if (marked.Length == 0)
            {
                if (open.Where(Heads).Select(DimensionAt).Distinct().Count() > 1)
                {
                    // "O principal porto e o principal país" são duas perguntas.
                    throw new NotUnderstoodException("Pergunte uma lista de cada vez, ou cruze as duas, como “país por porto”.");
                }

                return crosses ? throw new NotUnderstoodException("Diga as duas listas, como “cruze país com porto”.") : alone;
            }

            var said = open.Where(index => marked.Contains(index) || Asks(index) || (index + 1 < Tokens.Count && marked.Contains(index + 1) && !Each(index + 1)) || (index + 2 < Tokens.Count && marked.Contains(index + 2) && !Each(index + 2) && Tokens[index + 1].Key is "e" or "x") || (index + 3 < Tokens.Count && marked.Contains(index + 3) && !Each(index + 3) && Tokens[index + 1].Key == "e")).Select(index => (Index: index, Dimension: DimensionAt(index))).ToList();
            if (alone is { } first && !open.Select(DimensionAt).Contains(first))
            {
                // "De onde", "quem" e "fornecedor" pedem uma lista sem dizer o nome dela.
                said.Insert(0, (-1, first));
            }
            else if (what)
            {
                said.Insert(0, (-1, Dimension.Product));
            }

            var lists = said.Select(item => item.Dimension).Distinct().ToArray();
            if (lists.Length > 2)
            {
                throw new NotUnderstoodException("Cruzo duas listas por vez.");
            }

            if (lists.Length == 1)
            {
                _crosses = crosses;
                return lists[0];
            }

            var wanted = said.Find(item => !marked.Contains(item.Index));
            var asked = wanted != default && said.TrueForAll(item => item.Dimension == wanted.Dimension || Each(item.Index));
            var each = said.Where(item => item.Index >= 0 && Tokens[item.Index - (item.Index > 0 ? 1 : 0)].Key == "cada").Select(item => item.Dimension).Distinct().ToArray();
            _leads = orders && asked && !crosses;
            var by = _leads ? wanted.Dimension : each.Length == 1 ? each[0] : lists[0];
            _across = lists.First(dimension => dimension != by);
            _single = _leads && (wanted.Index < 0 ? !what && !Any("principais", "maiores", "menores", "melhores", "fornecedores") : IsSingular(Tokens[wanted.Index].Key));
            if (_leads)
            {
                return by;
            }

            return Paired(by, _across.Value);
        }

        private Dimension CrossedWith(Dimension with, ImportQuestion? previous)
        {
            var by = !Follows ? null : previous!.Kind == QuestionKind.Evolution ? Dimension.Month : previous.By;
            return by is null || by == with ? throw new NotUnderstoodException("Diga as duas listas, como “cruze país com porto”.") : Paired(by.Value, with);
        }

        /// <summary>Guarda a segunda lista e devolve a das linhas. O tempo fica sempre na segunda.</summary>
        private Dimension Paired(Dimension by, Dimension across)
        {
            if (IsTime(by) && IsTime(across))
            {
                throw new NotUnderstoodException("Escolha um só: mês, trimestre, semestre ou ano.");
            }

            if ((by, across) is (Dimension.Country, Dimension.Continent) or (Dimension.Continent, Dimension.Country) or (Dimension.State, Dimension.Region) or (Dimension.Region, Dimension.State))
            {
                throw new NotUnderstoodException(by is Dimension.Country or Dimension.Continent ? "Liste por país ou por continente." : "Liste por UF ou por região.");
            }

            (by, _across) = IsTime(by) ? (across, by) : (by, across);
            return by;
        }

        private Dimension DimensionAt(int index) => Words.Dimensions[Tokens[index].Key] is var dimension && dimension == Dimension.Region && Any("mundo") ? Dimension.Continent : dimension;

        /// <summary>"Por país", "cada porto", "por país e porto", "mês a mês": palavras que só servem para separar.</summary>
        private bool Marks(int index)
        {
            var before = index > 0 ? Tokens[index - 1].Key : "";
            return Each(index)
                || (index > 1 && before is "e" or "x" && Words.Dimensions.ContainsKey(Tokens[index - 2].Key))
                || (index > 2 && before is "o" or "a" or "os" or "as" && Tokens[index - 2].Key == "e" && Words.Dimensions.ContainsKey(Tokens[index - 3].Key))
                || (index > 0 && Tokens[index].Before.Trim() is "," or "/" && Words.Dimensions.ContainsKey(before))
                || Contains(Tokens[index].Key, "a", Tokens[index].Key)
                || Tokens[index].Key is "anual" or "anuais" or "anualmente" or "trimestral" or "trimestrais" or "trimestralmente" or "semestral" or "semestrais" or "semestralmente";
        }

        private bool Each(int index) => index > 0 && Tokens[index - 1].Key is "por" or "cada";

        /// <summary>"Quais produtos", "o principal porto", "origens da acetona" pedem uma lista; "o valor do produto", não.</summary>
        private bool Asks(int index) => Words.ListedDimensions.Contains(Tokens[index].Key) || !IsSingular(Tokens[index].Key)
            || Enumerable.Range(Math.Max(0, index - 2), Math.Min(index, 2)).Any(before => Tokens[before].Key is "qual" or "que" or "quais" || Words.Most.Contains(Tokens[before].Key) || Words.Least.Contains(Tokens[before].Key) || Words.Best.Contains(Tokens[before].Key))
            || (index + 1 < Tokens.Count && (Words.Most.Contains(Tokens[index + 1].Key) || Words.Least.Contains(Tokens[index + 1].Key) || Tokens[index + 1].Key == "que"));

        /// <summary>"Qual o principal porto", "o país que mais vende": a pergunta é sobre esta lista.</summary>
        private bool Heads(int index)
        {
            bool Orders(int at) => at >= 0 && at < Tokens.Count && (Words.Most.Contains(Tokens[at].Key) || Words.Least.Contains(Tokens[at].Key) || Words.Best.Contains(Tokens[at].Key));
            return Orders(index - 1) || (index > 0 && Tokens[index - 1].Key is "qual" or "quais");
        }

        /// <summary>
        /// "Valor, peso e preço por país": os números ditos em sequência, na ordem em que foram ditos. Vazio quando a
        /// pergunta fala de um só. Números separados na frase são duas perguntas.
        /// </summary>
        private List<Measure> ReadMeasures()
        {
            List<(int Start, int End, Measure? Measure)> found = [];
            for (var index = 0; index < Tokens.Count; index++)
            {
                if (!_used[index] && MeasureAt(index) is { } item)
                {
                    found.Add((index, item.End, item.Measure));
                    index = item.End - 1;
                }
            }

            List<(int Start, int End, Measure? Measure)> run = [];
            foreach (var item in found)
            {
                if (run.Count > 0 && Joined(run[^1].End, item.Start))
                {
                    run.Add(Told(item));
                }
                else if (run.Count > 0 && run.TrueForAll(other => other.Measure != item.Measure) && FollowsAnd(item.Start))
                {
                    throw Scattered();
                }
                else if (run.Count < 2)
                {
                    run = [item];
                }
            }

            var measures = run.Select(item => item.Measure).Distinct().ToArray();
            if (measures.Length < 2)
            {
                return [];
            }

            if (found.Exists(item => !run.Exists(other => other.Start == item.Start) && !measures.Contains(item.Measure)))
            {
                throw Scattered();
            }

            if (measures.Contains(null))
            {
                throw new NotUnderstoodException("Pergunte um número de cada vez.");
            }

            foreach (var item in run)
            {
                Use(item.Start, item.End);
                for (var index = item.Start; index < item.End; index++)
                {
                    // Em "valor e preço médio por mês", ninguém pediu a média mensal.
                    Tokens[index] = Tokens[index].Key is "medio" or "medios" ? Tokens[index] with { Key = "@" } : Tokens[index];
                }
            }

            return [.. measures.Select(measure => measure!.Value)];

            static NotUnderstoodException Scattered() => new("Diga os números juntos, como “valor e peso por país”, ou pergunte um de cada vez.");

            bool Joined(int from, int to)
            {
                var between = Tokens[from..to];
                return between.TrueForAll(token => token.Key == "e" || Words.Articles.Contains(token.Key))
                    && (between.Exists(token => token.Key == "e") || Tokens[from].Before.Trim() is "," or "/");
            }

            // "Preço CIF e FOB" são dois preços. Em "valor e frete por quilo", não dá para saber se o valor também é por quilo.
            (int Start, int End, Measure? Measure) Told((int Start, int End, Measure? Measure) item)
            {
                var first = run[0];
                var bare = Tokens[item.Start].Key is "cif" or "fob" or "frete" or "fretes" or "seguro" or "seguros";
                if (!bare)
                {
                    return item;
                }

                var priced = Tokens[first.Start].Key is "preco" or "precos" && Tokens[first.Start..first.End].Exists(token => token.Key is "cif" or "fob" or "frete" or "fretes");
                return priced ? item with { Measure = PerKilo(item.Measure) }
                    : item.Measure is { } measure && ImportQuestion.IsPrice(measure) && run.Exists(other => other.Measure is { } earlier && !ImportQuestion.IsPrice(earlier) && earlier != Measure.Weight) ? item with { Measure = null }
                    : item;
            }

            bool FollowsAnd(int start)
            {
                var index = start - 1;
                while (index > 0 && (Words.Articles.Contains(Tokens[index].Key) || Tokens[index].Key is "maior" or "menor" or "maiores" or "menores"))
                {
                    index--;
                }

                return index > 0 && Tokens[index].Key == "e";
            }
        }

        /// <summary>O número dito a partir de uma palavra e onde a expressão termina. Sem medida, é uma contagem.</summary>
        private (Measure? Measure, int End)? MeasureAt(int start)
        {
            string At(int index) => index < Tokens.Count ? Tokens[index].Key : "";
            var word = At(start);
            if (word is "quantidade" or "numero" && At(start + 1) == "de")
            {
                var counted = At(start + 2);
                if (Words.Records.Contains(counted) && counted[^1] == 's')
                {
                    return (Measure.Records, start + 3);
                }

                if (Words.Dimensions.ContainsKey(counted))
                {
                    return (null, start + 3);
                }
            }

            Measure? measure = word switch
            {
                "valor" or "valores" or "cif" => Measure.Value,
                "fob" => Measure.Fob,
                "frete" or "fretes" => Measure.Freight,
                "seguro" or "seguros" => Measure.Insurance,
                "peso" or "pesos" or "volume" or "volumes" or "quantidade" => Measure.Weight,
                "preco" or "precos" => Measure.Price,
                "registros" => Measure.Records,
                _ => null,
            };
            if (measure is null)
            {
                return null;
            }

            var end = start + 1;
            var each = measure == Measure.Price;
            if (word is "valor" or "valores" or "preco" or "precos")
            {
                // "Valor do frete", "preço FOB". Em "preço, frete", a vírgula separa dois números.
                var next = At(end) is "do" or "de" or "dos" ? end + 1 : end;
                var listed = next < Tokens.Count && Tokens[end..(next + 1)].Exists(token => token.Before.Trim() is "," or "/");
                Measure? narrower = listed ? null : At(next) switch { "frete" or "fretes" => Measure.Freight, "seguro" or "seguros" => Measure.Insurance, "fob" => Measure.Fob, "cif" => Measure.Value, _ => null };
                (measure, end) = narrower is null ? (each ? Measure.Value : measure, end) : (narrower, next + 1);
            }

            while (true)
            {
                if (At(end) is "total" or "totais" or "importado" or "importados" or "importada" or "importadas")
                {
                    end++;
                }
                else if (At(end) is "medio" or "medios" or "unitario" or "unitarios")
                {
                    (each, end) = (true, end + 1);
                }
                else if (At(end) is "por" or "o" or "do" or "no" or "pelo" && At(end + 1) is "kg" or "quilo")
                {
                    (each, end) = (true, end + 2);
                }
                else if (At(end) == "em" && At(end + 1) is "kg" or "quilos" or "dolar" or "dolares")
                {
                    end += 2;
                }
                else
                {
                    break;
                }
            }

            return (each ? PerKilo(measure) : measure, end);
        }

        private static Measure? PerKilo(Measure? measure) => measure switch
        {
            Measure.Value or Measure.Price => Measure.Price,
            Measure.Fob or Measure.FobPrice => Measure.FobPrice,
            Measure.Freight or Measure.FreightPrice => Measure.FreightPrice,
            _ => null,
        };

        /// <summary>O maior em valor pode não ser o maior em peso: com os dois, só a lista responde.</summary>
        private void RefuseOneWinner(Dimension? by, bool byPrice, bool lowest)
        {
            var many = Any("maiores", "principais", "top", "ranking") || Tokens.Exists(token => Words.Dimensions.ContainsKey(token.Key) && !IsSingular(token.Key));
            if (lowest || byPrice || IsTime(by) || !many)
            {
                throw new NotUnderstoodException("Peça o maior ou o menor de um número de cada vez.");
            }
        }

        /// <summary>Vários números por mês são uma tabela; um só volta a ser o gráfico.</summary>
        private static ImportQuestion Listed(ImportQuestion question, bool orders, ImportQuestion? previous = null)
        {
            if (question.Also.Count > 0 && !orders && (question.Kind == QuestionKind.Evolution || question is { Kind: QuestionKind.Ranking, By: Dimension.Month }))
            {
                return question with { Kind = QuestionKind.Ranking, By = Dimension.Month, Chronological = true, Rows = ImportQuestion.MaximumRows };
            }

            return !orders && question is { Also.Count: 0, Kind: QuestionKind.Ranking, By: Dimension.Month } && previous is { Also.Count: > 0, By: Dimension.Month }
                ? question with { Kind = QuestionKind.Evolution, By = null, Chronological = false, Rows = 5 } : question;
        }

        /// <summary>"China e Índia, lado a lado" e "2024 e 2025 lado a lado" comparam; com uma lista, a tabela já é assim.</summary>
        private void JoinSides()
        {
            for (var index = 0; index + 2 < Tokens.Count; index++)
            {
                if (Tokens[index].Key == "lado" && Tokens[index + 1].Key == "a" && Tokens[index + 2].Key == "lado")
                {
                    var compares = _countries.Count > 1 || _codes.Count > 1 || _states.Count > 1 || _places.Count > 1 || _regions.Count > 1 || Tokens.Count(token => token.Year > 0) > 1
                        || !Tokens.Exists(token => Words.Dimensions.ContainsKey(token.Key));
                    Tokens[index] = Tokens[index] with { Key = compares ? "comparando" : "a" };
                    Tokens[index + 2] = Tokens[index + 2] with { Key = "a" };
                }
            }
        }

        private static bool IsSingular(string word) => word is "pais" or "mes" || word[^1] != 's';

        /// <summary>"Mensal", "mês a mês".</summary>
        private bool Monthly() => Any("mensal", "mensais", "mensalmente") || Contains("mes", "a", "mes");

        /// <summary>"Variação mensal de janeiro a março" quer cada mês do intervalo; "variação de janeiro a março", os dois extremos.</summary>
        private bool SaysEachPeriod() => Monthly() || Enumerable.Range(0, Tokens.Count).Any(index =>
            Words.Dimensions.TryGetValue(Tokens[index].Key, out var dimension) && IsTime(dimension)
            && (Tokens[index].Key.StartsWith("anua", StringComparison.Ordinal) || Tokens[index].Key.Contains("estra", StringComparison.Ordinal)
                || (index > 0 && Tokens[index - 1].Key is "por" or "cada" or "que" or "qual" or "quais" or "quantos") || (index + 1 < Tokens.Count && Tokens[index + 1].Key == "que")));

        /// <summary>"Em que meses caiu" pede só as quedas; "o crescimento mensal" pede todos os meses.</summary>
        private Turn Turns(bool declines, bool orders)
        {
            var chooses = orders || Any("quando") || Enumerable.Range(0, Tokens.Count).Any(index =>
                Words.Dimensions.TryGetValue(Tokens[index].Key, out var dimension) && IsTime(dimension) && ((index > 0 && Tokens[index - 1].Key is "que" or "quais" or "qual" or "quantos") || (index + 2 < Tokens.Count && Tokens[index + 1].Key == "em" && Tokens[index + 2].Key == "que")));
            var neutral = !declines && !Tokens.Exists(token => Words.Growth.Contains(token.Key) && !Words.Neither.Contains(token.Key));
            return !chooses || neutral ? Turn.Any : declines ? Turn.Fall : Turn.Rise;
        }

        private void RefuseStepReference(Dimension by)
        {
            if (_reference == Reference.PreviousYear && by != Dimension.Year)
            {
                throw new NotUnderstoodException("Mês a mês, só comparo com o período logo antes.");
            }

            _reference = Reference.None;
        }

        /// <summary>Um trimestre pela metade contra um inteiro não é variação.</summary>
        private static void RefusePartialSteps(QuestionKind kind, Dimension? by, MonthRange period)
        {
            var size = by switch { Dimension.Quarter => 3, Dimension.Semester => 6, Dimension.Year => 12, _ => 1 };
            if (kind == QuestionKind.Steps && !period.Months.Any(month => (month.Number - 1) % size == 0 && month.Index + size - 1 <= period.End.Index))
            {
                throw new NotUnderstoodException($"{period.ShortLabel} não tem um {(size == 3 ? "trimestre" : size == 6 ? "semestre" : "ano")} completo.");
            }
        }

        /// <summary>O que uma tabela de duas listas ainda não faz. Responder sem isso seria responder outra coisa.</summary>
        private void RefuseCrossed(bool changes, bool counts, bool shares, bool priced)
        {
            if (_across is null)
            {
                return;
            }

            if (changes && !(Any(Words.Compare) && !Any(Words.Growth) && !Any(Words.Decline) && _reference == Reference.None && _codes.Count + _countries.Count + _states.Count + _places.Count > 1))
            {
                throw new NotUnderstoodException(NoCrossedChange);
            }

            if (counts)
            {
                throw new NotUnderstoodException("Conto uma lista de cada vez.");
            }

            if ((shares && !_leads) || (Any(Words.Average) && !Any(Words.Price)))
            {
                throw new NotUnderstoodException($"{(shares ? "A participação" : "A média")} sai por uma lista de cada vez.");
            }

            if (!_leads && (Any(Words.Least) || Any(Words.Best) || (priced && Any(Words.Most))))
            {
                throw new NotUnderstoodException("Com duas listas, mostro primeiro as de maior valor.");
            }
        }

        /// <summary>"Importações da China por país e por ano": com uma origem só, resta a lista dos anos.</summary>
        private Dimension? Alone(Dimension? by)
        {
            if (_across is null)
            {
                return by;
            }

            bool IsOne(Dimension? dimension) => FilterOf(dimension) is { Count: 1 } && SaidRegions(dimension!.Value) == 0;
            if (!IsOne(by) && !IsOne(_across))
            {
                return by;
            }

            var left = IsOne(by) ? _across : by;
            (_across, _leads) = (null, false);
            return left;
        }

        /// <summary>Onde continua "a acetona que veio da China" depois de "que veio da"; nulo se não for isso.</summary>
        private int? RelativeEnd(int position, bool clause)
        {
            var word = Tokens[position].Key;
            if (_used[position] || !(word is "que" or "vinda" or "vindas" or "vindo" or "vindos" or "importada" or "importadas" or "importado" or "importados" or "comprada" or "compradas" or "comprado" or "comprados" || (clause && word is "para" or "pra" or "por" or "pelo" or "pela" or "em" or "no" or "na")))
            {
                return null;
            }

            for (var next = position + 1; next < Tokens.Count; next++)
            {
                if (_mentions.Exists(mention => mention.Start == next))
                {
                    return next;
                }

                if (_used[next] || !(Words.WithoutFillers.Contains(Tokens[next].Key) || Tokens[next].Key is "importada" or "importadas" or "comprada" or "compradas"))
                {
                    return null;
                }
            }

            return null;
        }

        /// <summary>As combinações que saem da conta: as que já valiam e as desta pergunta.</summary>
        private IReadOnlyList<Exclusion> Exceptions(IReadOnlyList<Exclusion> kept, Selection selection)
        {
            if (selection.Base == ImportBase.Municipal && _except.Exists(mentions => mentions.Exists(mention => mention.Dimension == Dimension.Product)))
            {
                // Tirar o grupo inteiro da China tiraria muito mais do que a acetona.
                throw new NotUnderstoodException("Por município, a fonte só separa o grupo SH4. Diga os produtos que devem entrar.");
            }

            // "E da acetona da China?" depois de excluí-la pede justamente ela.
            var added = _except.Select(mentions => Excluded(mentions, selection.Base == ImportBase.Municipal)).ToArray();
            Exclusion[] all = [.. kept.Where(exclusion => !exclusion.Covers(selection) && exclusion.Within(selection) is not null && !added.Any(item => item.Label == exclusion.Label)), .. added];
            return added.Any(exclusion => exclusion.Covers(selection)) ? throw new NotUnderstoodException("Não sobra nada depois dessa exclusão.") : all;
        }

        /// <summary>"E com a acetona da China?" devolve o que tinha saído.</summary>
        private IReadOnlyList<Exclusion> Readmitted(IReadOnlyList<Exclusion> kept, bool municipal)
        {
            if (_codes.Count == 0 || kept.Count == 0)
            {
                return kept;
            }

            Mention[] said = [.. new[] { Dimension.Product, Dimension.Country, Dimension.State, Dimension.Place }.Where(dimension => FilterOf(dimension)!.Count > 0)
                .Select(dimension => new Mention(dimension, 0, 0, [.. FilterOf(dimension)!])), .. _regions];
            var back = Excluded(said, municipal);
            Exclusion[] rest = [.. kept.Where(exclusion => !(Same(exclusion.Codes, back.Codes) && Same(exclusion.Countries, back.Countries) && Same(exclusion.States, back.States) && Same(exclusion.Places, back.Places)))];
            if (rest.Length < kept.Count)
            {
                _codes.Clear();
                _countries.Clear();
                _states.Clear();
                _places.Clear();
                _regions.Clear();
            }

            return rest;

            static bool Same(IReadOnlyList<string> left, IReadOnlyList<string> right) => left.ToHashSet(StringComparer.Ordinal).SetEquals(right);
        }

        private static Exclusion Excluded(IReadOnlyList<Mention> mentions, bool municipal)
        {
            IReadOnlyList<string> Of(Dimension dimension) => [.. mentions.Where(mention => mention.Dimension == dimension).SelectMany(mention => mention.Values)
                .Select(value => dimension == Dimension.Product && municipal ? value[..4] : value).Distinct(StringComparer.Ordinal)];
            var names = mentions.GroupBy(mention => mention.Dimension).Select(group => string.Join(", ", group.SelectMany(
                mention => mention.Region.Length > 0 ? [mention.Region] : Of(group.Key).Where(value => mention.Values.Any(said => said.StartsWith(value, StringComparison.Ordinal))).Select(value => NameOf(group.Key, value, municipal))).Distinct(StringComparer.Ordinal))).ToArray();
            return new Exclusion(Of(Dimension.Product), Of(Dimension.Country), Of(Dimension.State), Of(Dimension.Place), $"{names[0]} ({string.Join(", ", names.Skip(1))})");
        }
    }
}
