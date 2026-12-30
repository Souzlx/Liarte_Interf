namespace LIARTE.Modules.Assistant.Domain;

/// <summary>Troca a escrita de mensagem pelas palavras por extenso, antes de qualquer outra regra.</summary>
public sealed partial class QuestionReader
{
    private sealed partial class Reading
    {
        private void Unfold()
        {
            DropCalls();
            UnfoldWords();
            UnfoldParts();
            JoinBroken();
            UnfoldSpeech();
            UnfoldSince();
            RefuseFuture();
            UnfoldExpressions();
            DropPeople();
            DropAccompaniments();
            UnfoldElapsed();
            UnfoldAims();
        }

        /// <summary>"Mano, ...", "cara, ...": só no começo e antes de uma vírgula ou de uma palavra de pergunta.</summary>
        private void DropCalls()
        {
            for (var end = 0; end < Math.Min(4, Tokens.Count - 1) && Shorthand.Calls.Contains(Tokens[end].Key); end++)
            {
                var next = Tokens[end + 1];
                var asks = next.Key is "qual" or "quais" or "quanto" or "quanta" or "quantos" or "quantas" or "quem" or "onde" or "quando" || Shorthand.Word(next.Key) is ["qual" or "quais" or "quanto" or "quantos" or "quem" or "onde" or "quando", ..];
                if (next.Before.AsSpan().IndexOfAny(",.:;!…") >= 0 || (asks && Tokens[end].Key is not ("e" or "uma" or "veja" or "bem" or "bom")))
                {
                    Tokens.RemoveRange(0, end + 1);
                    Tokens[0] = Tokens[0] with { Before = "" };
                    end = -1;
                }
            }
        }

        private void UnfoldWords()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                var token = Tokens[index];
                var next = index + 1 < Tokens.Count ? Tokens[index + 1] : null;
                if (!_owner._vocabulary.Contains(token.Key) && Shorthand.Unstretched(token.Key) is var plain && plain != token.Key)
                {
                    Tokens[index] = token = token with { Key = plain };
                }

                // "N-butila", "p-xileno" e "d'Oeste" são nomes.
                if (next?.Before is "-" or "'" or "’" || token.Before is "-")
                {
                    continue;
                }

                var slashed = next is not null && next.Before.StartsWith('/');
                string[]? words = token.Key switch
                {
                    "s" when slashed => ["sem"],
                    "c" when slashed || (token.Raw == "c" && next is not null) => ["com"],
                    "p" when slashed || (token.Raw == "p" && next is not null) => ["para"],
                    "d" when token.Raw == "d" && next is not null => ["de"],
                    "n" when token.Raw == "n" && next is not null => ["não"],

                    // "2º sem de 2025"; "os 2 sem a China" continua sendo uma exclusão.
                    "sem" when index > 0 && (Words.Ordinals.ContainsKey(Tokens[index - 1].Key) || Tokens[index - 1].Key is "1" or "2") && (next is null || next.Year > 0 || (next.Key is "de" or "do" or "deste" or "desse" && index + 2 < Tokens.Count && (Tokens[index + 2].Year > 0 || Tokens[index + 2].Key == "ano"))) => ["semestre"],

                    // CE e MT são estados, a não ser em "cê sabe" e "mt caro".
                    "ce" when next is null || !Shorthand.AfterYou.Contains(next.Key) => null,
                    "mt" when next is null || !Shorthand.AfterVery.Contains(next.Key) => null,
                    "ult" or "ults" => [IsRecordsOrTime(next) ? "última" : "últimos"],
                    _ => Shorthand.Word(token.Key),
                };
                if (words is not null)
                {
                    index += Replace(index, 1, words) - 1;
                }
            }
        }

        /// <summary>"1 semestre 2025" é "primeiro semestre de 2025"; "2 trimestres" continua sendo quantidade. O "mesmo" do fim só reforça.</summary>
        private void UnfoldParts()
        {
            for (var index = 0; index + 2 < Tokens.Count; index++)
            {
                var last = Tokens[index + 1].Key switch { "semestre" => 2, "trimestre" => 4, _ => 0 };
                var year = Tokens[index + 2].Key is "de" or "do" && index + 3 < Tokens.Count ? Tokens[index + 3] : Tokens[index + 2];
                if (Tokens[index].Number >= 1 && Tokens[index].Number <= last && (year.Year > 0 || year.Key == "ano"))
                {
                    Replace(index, 1, [Words.Ordinals.First(pair => pair.Value == Tokens[index].Number).Key]);
                }
            }

            // "Acetato e etila": etila sozinha não é produto, então o "e" é um "de" sem o "d".
            for (var index = 1; index + 1 < Tokens.Count; index++)
            {
                if (Tokens[index].Key == "e" && ((Tokens[index - 1].Stem is "acetato" or "acrilato" or "metacrilato" && Tokens[index + 1].Key is "etila" or "butila" or "propila" or "metila")
                    || (Tokens[index - 1].Key == "resina" && Tokens[index + 1].Key == "petroleo")))
                {
                    Replace(index, 1, ["de"]);
                }
            }

            if (Tokens.Count > 2 && Tokens[^1].Key == "mesmo" && !Words.Articles.Contains(Tokens[^2].Key))
            {
                Tokens.RemoveAt(Tokens.Count - 1);
            }
        }

        /// <summary>"Quanti dade" e "a cetona": um nome partido em dois, quando as partes sozinhas não dizem nada.</summary>
        private void JoinBroken()
        {
            for (var index = 0; index + 1 < Tokens.Count; index++)
            {
                var (left, right) = (Tokens[index], Tokens[index + 1]);
                var whole = left.Key + right.Key;
                if (whole.Length >= 7 && right.Before == " " && !(IsPlain(left.Key) && IsPlain(right.Key)) && (_owner._names.ContainsKey(whole) || Words.Known.Contains(whole)))
                {
                    Replace(index, 2, [whole]);
                }
            }

            bool IsPlain(string key) => key.Any(char.IsAsciiDigit) || Words.Neutral.Contains(key) || Words.Links.Contains(key) || _owner._vocabulary.Contains(key) || _owner._vocabulary.Contains(Singular(key)) || Words.Common.Contains(key);
        }

        private static bool IsRecordsOrTime(Token? next) => next is not null && (Words.Records.Contains(next.Key) || next.Key is "vez" or "imp" or "imps");

        /// <summary>"De 2024 pra cá" é "desde 2024"; "de um ano pra cá", "nos últimos 12 meses". Já em "vem pra cá", o destino é o Brasil.</summary>
        private void UnfoldSince()
        {
            // "De março até agora" diz o mesmo; "do começo do ano até agora" tem regra própria.
            var here = Enumerable.Range(0, Math.Max(0, Tokens.Count - 1)).FirstOrDefault(index => (Tokens[index].Key is "pra" or "para" && Tokens[index + 1].Key == "ca")
                || (Tokens[index].Key == "ate" && !Any("inicio", "comeco") && (Tokens[index + 1].Key is "agora" or "aqui" or "hoje" || (Tokens[index + 1].Key == "o" && Is(index + 2, "momento")))), -1);
            if (here < 0)
            {
                return;
            }

            var isUntil = Tokens[here].Key == "ate";
            var length = isUntil && Tokens[here + 1].Key == "o" ? 3 : 2;
            var from = Enumerable.Range(0, here).FirstOrDefault(index => here - index <= 6 && Tokens[index].Key is "de" or "do" or "da" or "desde" && IsSince(index + 1, here), -1);
            if (from >= 0)
            {
                Tokens.RemoveRange(here, length);
                if (Count(from + 1) is not null)
                {
                    Replace(from, 1, ["nos", "últimos"]);
                }
                else if (Tokens[from].Key != "desde")
                {
                    Replace(from, 1, Tokens[from].Key == "de" ? ["desde"] : ["desde", Tokens[from].Key[1..]]);
                }
            }
            else if (!isUntil)
            {
                Tokens.RemoveRange(here, length);
            }
        }

        private bool IsSince(int start, int end) => start < end && Tokens[start..end].TrueForAll(token =>
            token.Year > 0 || token.IsNumber || Words.Months.ContainsKey(token.Key) || Words.Numbers.ContainsKey(token.Key) || Words.Units.ContainsKey(token.Key) || token.Key is "de" or "do" or "o" or "passado" or "retrasado" or "anterior" or "inicio" or "comeco");

        private void UnfoldExpressions()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                // "Com relação à acetona, ..." apresenta o assunto; "em relação a 2024" compara.
                if (index + 2 < Tokens.Count && Tokens[index].Key is "com" or "em" && Tokens[index + 1].Key == "relacao" && Tokens[index + 2].Key is "a" or "ao" or "as" or "aos" && index == 0 && !StartsPeriod(3))
                {
                    Replace(0, 3, ["sobre"]);
                }

                if (Shorthand.Expression([.. Tokens.Skip(index).Take(8).Select(token => token.Key)], 0) is not { } found || (found.Words.Length == 0 && (found.Length == Tokens.Count || (Tokens[index].Key == "ate" && Any("inicio", "comeco")))))
                {
                    continue;
                }

                if (IsInName(index, found.Length))
                {
                    index += found.Length - 1;
                    continue;
                }

                index += Replace(index, found.Length, found.Words) - 1;
            }
        }

        /// <summary>"Quanto vamos importar?" e "o preço vai subir?" pedem uma previsão; os números do passado enganariam.</summary>
        private void RefuseFuture()
        {
            for (var index = 0; index + 1 < Tokens.Count; index++)
            {
                var (key, next) = (Tokens[index].Key, Tokens[index + 1].Key);
                var asks = index > 0 && Tokens[index - 1].Key is "quanto" or "quantos" or "quantas" or "quando" or "que" or "quais" or "onde";
                if ((key is "vai" or "vao" or "ira" or "irao" or "deve" or "devem" or "pode" or "podem" && next is "subir" or "cair" or "aumentar" or "diminuir" or "crescer" or "baixar" or "custar" or "reduzir" or "melhorar" or "piorar")
                    || (asks && key is "vou" or "vamos" or "vai" or "vao" or "iremos" or "devemos" or "devo" or "precisamos" or "preciso" or "pretendemos" or "esperamos" or "queremos" && next is "importar" or "comprar" or "gastar" or "pagar" or "trazer" or "receber" or "chegar" or "ter"))
                {
                    if (Tokens[index].Key is "devo" or "devemos" && next == "comprar" && Tokens[index - 1].Key == "quando")
                    {
                        continue;
                    }

                    throw new NotUnderstoodException("A base mostra o que já foi importado. Não faço previsões.");
                }
            }
        }

        /// <summary>
        /// "Procure em março de 2025 em específico" é "procure em março de 2025". Só saem palavras comuns, nunca uma que a
        /// base conheça ou que não se saiba o que é.
        /// </summary>
        private void DropPeople()
        {
            for (var index = 0; index < Tokens.Count; index++)
            {
                // "Minha avó quer saber o preço" e "quanto importamos, para o meu primo".
                var start = index;
                var isFor = Tokens[index].Key is "para" or "pra" or "pro";
                var end = isFor ? index + 1 : index;
                var owned = 0;
                while (end < Tokens.Count && (Words.Articles.Contains(Tokens[end].Key) || Tokens[end].Key is "meu" or "minha" or "meus" or "minhas" or "nosso" or "nossa" or "seu" or "sua" or "um" or "uma"))
                {
                    owned += Words.Articles.Contains(Tokens[end].Key) ? 0 : 1;
                    end++;
                }

                if (end == start + (isFor ? 1 : 0) && Tokens[start].Key != "pro" || end >= Tokens.Count || !Associations.People.Contains(Tokens[end].Key))
                {
                    continue;
                }

                end++;
                var asked = 0;
                while (!isFor && end < Tokens.Count && (Tokens[end].Key is "me" or "nos" or "ja" or "esta" or "ta" or "vive" or "sempre" || Curious.Contains(Tokens[end].Key)))
                {
                    asked += Curious.Contains(Tokens[end].Key) ? 1 : 0;
                    end++;
                }

                if (isFor ? owned > 0 || Tokens[end - 1].Key is not ("cliente" or "clientes" or "familia") : asked > 0)
                {
                    Replace(start, end - start, []);
                    index = -1;
                }
            }
        }

        private static readonly HashSet<string> Curious = ["quer", "querem", "queria", "queriam", "saber", "pediu", "pediram", "pede", "pedindo", "perguntou", "perguntaram", "pergunta", "perguntando", "precisa", "precisam", "precisava", "solicitou", "solicitaram", "mandou", "cobrou", "cobrando", "falou", "disse", "comentou", "conhecer", "ver", "entender", "gostaria", "deseja"];

        private void DropAccompaniments()
        {
            List<Token> kept = [.. Tokens];
            for (var index = 0; index < Tokens.Count;)
            {
                var (length, asks) = CommonWords.Phrase([.. Tokens.Skip(index).Take(8).Select(token => token.Key)], 0);
                if (asks && (index + length == Tokens.Count || !Asking.Contains(Tokens[index + length].Key)))
                {
                    length = 0;
                }

                // "Mais especificamente em março" só acompanha; em "a que mais especificamente caiu", o "mais" é do pedido.
                if (length == 2 && Tokens[index].Key == "mais" && index + 2 < Tokens.Count && Tokens[index + 2] is { Year: 0 } after
                    && after.Before.AsSpan().IndexOfAny(",.:;") < 0 && !Leading.Contains(after.Key) && !Words.Months.ContainsKey(after.Key) && Names(index + 2) is null)
                {
                    Replace(index + 1, 1, []);
                    index++;
                    continue;
                }

                length = length == 0 && Accompanies(index) ? 1 : length;
                if (length == 0 || IsInName(index, length))
                {
                    index += Math.Max(1, length);
                    continue;
                }

                Replace(index, length, []);
            }

            if (Tokens.Count == 0)
            {
                Tokens.AddRange(kept);
            }
        }

        private static readonly HashSet<string> Leading = ["em", "no", "na", "nos", "nas", "de", "do", "da", "dos", "das", "o", "a", "os", "as", "para", "pra", "por", "pelo", "pela", "entre", "desde", "sobre", "quanto", "qual", "quais", "quem"];
        private static readonly HashSet<string> Asking = ["qual", "quais", "quanto", "quanta", "quantos", "quantas", "quem", "onde", "quando", "que", "se", "de", "o", "a", "os", "as"];

        private bool Accompanies(int index)
        {
            var (key, previous) = (Tokens[index].Key, index == 0 ? "" : Tokens[index - 1].Key);
            // "Ok" e "certo" abrem a frase e, no fim dela, só pedem confirmação.
            if ((_owner.IsOwn(key) && !(Words.Openers.Contains(key) && (index == Tokens.Count - 1 || Tokens[index + 1].Before.AsSpan().IndexOfAny(",.:;!?") >= 0))) || (index + 1 < Tokens.Count && Tokens[index + 1].Before is "-" or "'" or "’") || Tokens[index].Before is "-"
                || (Any("como") && key.StartsWith("calcul", StringComparison.Ordinal)))
            {
                return false;
            }

            return CommonWords.Knows(key) || _owner.Corrected(key) is not null || _owner.Nearest(key) is not null
                ? CommonWords.Accompanies(key, previous)
                : CommonWords.Corrected(key) is { } word && CommonWords.Accompanies(word, previous);
        }

        /// <summary>"Chapadão do Céu", "Salgado Filho" e "a cidade de Borá" são nomes de lugar, não expressões.</summary>
        private bool IsInName(int start, int length)
        {
            string[] said = [.. Tokens.Skip(start).Take(length).Select(token => token.Stem).Where(word => word.Length > 2)];
            if (said.Length == 0)
            {
                return false;
            }

            var before = start - 1;
            while (before >= 0 && Words.Links.Contains(Tokens[before].Key))
            {
                before--;
            }

            var after = start + length;
            while (after < Tokens.Count && Words.Links.Contains(Tokens[after].Key))
            {
                after++;
            }

            var titled = Tokens.Take(start).Any(token => Words.Municipal.Contains(token.Key));
            return _owner._generalPlaces.Concat(_owner._municipalPlaces).Any(place => place.Words.IsSupersetOf(said)
                && ((before >= 0 && place.Words.Contains(Tokens[before].Stem)) || (after < Tokens.Count && place.Words.Contains(Tokens[after].Stem)) || (titled && place.Words.IsSubsetOf(said))));
        }

        private bool StartsPeriod(int index) => index < Tokens.Count && (Tokens[index].Year > 0 || Words.Months.ContainsKey(Tokens[index].Key) || Words.Units.ContainsKey(Tokens[index].Key) || Tokens[index].Key is "periodo" or "mesmo" or "ultimo" or "ultimos");

        /// <summary>"Faz quanto tempo que não vem acetona" é "quando foi a última importação de acetona".</summary>
        private void UnfoldElapsed()
        {
            var start = Tokens.FindIndex(token => token.Key == "quanto");
            if (start < 0 || start + 1 >= Tokens.Count || Tokens[start + 1].Key != "tempo")
            {
                return;
            }

            var end = start + 2;
            while (end < Tokens.Count && Tokens[end].Key is "faz" or "tem" or "que" or "ja" or "a" or "gente" or "nos" or "o" or "brasil")
            {
                end++;
            }

            if (end + 1 >= Tokens.Count || Tokens[end].Key != "nao" || Tokens[end + 1].Key is not ("vem" or "chega" or "entra" or "importamos" or "compramos" or "trazemos" or "recebemos" or "importa" or "compra" or "traz" or "recebe" or "veio" or "chegou" or "entrou"))
            {
                return;
            }

            start = start > 0 && Tokens[start - 1].Key is "faz" or "ha" or "tem" or "a" ? start - 1 : start;
            Replace(start, end + 2 - start, ["quando", "foi", "a", "última", "importação", .. end + 2 < Tokens.Count && !Words.Articles.Contains(Tokens[end + 2].Key) ? ["de"] : Array.Empty<string>()]);
        }

        /// <summary>"O melhor mês para comprar" é o mais barato, não o de maior valor; "vende mais ou menos que em 2024" compara.</summary>
        private void UnfoldAims()
        {
            var best = Tokens.FindIndex(token => Words.Best.Contains(token.Key));
            for (var index = best + 1; best >= 0 && index + 1 < Tokens.Count && !Any(Words.Price); index++)
            {
                if (Tokens[index].Key is "para" or "pra" or "de" or "pro" && Tokens[index + 1].Key is "comprar" or "importar" or "trazer")
                {
                    Replace(index, 2, ["pelo", "preço", "de"]);
                    break;
                }
            }

            for (var index = 0; index + 1 < Tokens.Count; index++)
            {
                // Com frete, o preço é o CIF de sempre. Sem frete e sem seguro, é o FOB; tirar só o frete daria outro número.
                var end = index + 1;
                while (end < Tokens.Count && (Words.Articles.Contains(Tokens[end].Key) || Tokens[end].Key is "frete" or "seguro" || (end > index + 1 && Tokens[end].Key is "e" or "nem" or "ou" or "sem" && Tokens.Skip(end).Take(4).Any(token => token.Key is "frete" or "seguro"))))
                {
                    end++;
                }

                while (end > index && Words.Articles.Contains(Tokens[end - 1].Key))
                {
                    end--;
                }

                var said = Tokens.Skip(index).Take(end - index).Select(token => token.Key).ToArray();
                if (Tokens[index].Key == "sem" && said.Contains("frete") && said.Contains("seguro"))
                {
                    Replace(index, end - index, ["fob"]);
                }
                else if (Tokens[index].Key == "com" && said.Contains("frete") && Any(Words.Price) && !IsListed(index, end))
                {
                    Replace(index, end - index, []);
                }
            }

            var vague = Enumerable.Range(0, Math.Max(0, Tokens.Count - 3)).FirstOrDefault(index => Tokens[index].Key == "mais" && Tokens[index + 1].Key == "ou" && Tokens[index + 2].Key == "menos", -1);
            if (vague >= 0 && Tokens.FindIndex(vague + 3, token => token.Key == "que") > 0)
            {
                Replace(vague, 3, ["mais"]);
            }
        }

        /// <summary>"Importações com frete, preço e peso" pede três números; "o preço com frete" pede um.</summary>
        private bool IsListed(int start, int end)
        {
            while (end < Tokens.Count && (Tokens[end].Key == "e" || Words.Articles.Contains(Tokens[end].Key)))
            {
                end++;
            }

            return start > 0 && end < Tokens.Count && Tokens.FindIndex(end, token => Words.Price.Contains(token.Key)) >= 0
                && Tokens[end].Key is "preco" or "precos" or "valor" or "valores" or "peso" or "volume" or "quantidade" or "numero" or "registros" or "fob" or "cif" or "seguro";
        }

        /// <returns>Quantas palavras entraram no lugar.</returns>
        private int Replace(int index, int count, string[] words)
        {
            var before = Tokens[index].Before;
            Tokens.RemoveRange(index, count);
            Tokens.InsertRange(index, words.Select((word, position) => new Token(word, SearchText.Key(word), position == 0 ? before : " ")));
            if (index == 0 && words.Length == 0 && Tokens.Count > 0)
            {
                Tokens[0] = Tokens[0] with { Before = "" };
            }
            else if (words.Length == 0 && index < Tokens.Count && before.Contains(',', StringComparison.Ordinal) && string.IsNullOrWhiteSpace(Tokens[index].Before))
            {
                // "Venderam, se possível menos o butilglicol": a vírgula continua separando o que sobra.
                Tokens[index] = Tokens[index] with { Before = before };
            }

            return words.Length;
        }
    }
}
