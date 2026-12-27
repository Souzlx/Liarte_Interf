using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using Microsoft.Data.Sqlite;

namespace LIARTE.Modules.Imports.Infrastructure;

/// <summary>Parte de uma revisão, uma base em um mês, com a contagem e o SHA-256 esperados.</summary>
internal sealed record PartitionMember(long PartitionId, ImportBase Base, Month Month, long Rows, string Digest);

/// <summary>Relê os fatos gravados e confere contagem, conteúdo e rótulos derivados de cada partição.</summary>
internal static class StoreVerifier
{
    public static List<PartitionMember> ReadMembers(SqliteConnection connection, string sql, long id)
    {
        var members = new List<PartitionMember>();
        using var command = connection.Command(sql, id);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            members.Add(new PartitionMember(
                reader.GetInt64(0), (ImportBase)reader.GetInt32(1), Month.FromIndex(reader.GetInt32(2)), reader.GetInt64(3), reader.GetString(4)));
        }

        return members;
    }

    public static List<PartitionMember> ActiveMembers(SqliteConnection connection, long revisionId) => ReadMembers(
        connection,
        "SELECT p.id, m.base, m.month, p.rows, p.digest FROM manifest m JOIN partitions p ON p.id=m.partition_id WHERE m.revision_id=$1 ORDER BY m.base, m.month",
        revisionId);

    /// <summary>Exige todos os meses nas duas bases; uma lacuna nunca é resumida como intervalo contínuo.</summary>
    public static bool Covers(IReadOnlyCollection<PartitionMember> members, MonthRange period) =>
        members.Count == period.Count * 2
        && members.Select(member => (member.Base, member.Month)).ToHashSet()
            .SetEquals(period.Months.SelectMany(month => new[] { (ImportBase.General, month), (ImportBase.Municipal, month) }));

    public static void Verify(SqliteConnection connection, IEnumerable<PartitionMember> members, CancellationToken cancellationToken)
    {
        var dimensions = LoadVerifiedDimensions(connection);
        using var command = connection.Command(
            "SELECT product_id, state_id, country_id, place_id, fob, freight, insurance, kg FROM facts WHERE partition_id=$1 ORDER BY position", 0L);
        foreach (var member in members)
        {
            cancellationToken.ThrowIfCancellationRequested();
            command.Parameters[0].Value = member.PartitionId;
            using var reader = command.ExecuteReader();
            using var digest = new PartitionDigest(member.Base, member.Month);
            long rows = 0;
            while (reader.Read())
            {
                if (++rows % 4096 == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var product = Find(dimensions, reader.GetInt64(0), Dimension.Product(member.Base));
                var fact = new TradeFact
                {
                    Base = member.Base,
                    Month = member.Month,
                    Code = product.Code,
                    Description = product.Source,
                    State = Find(dimensions, reader.GetInt64(1), DimensionKind.State).Source,
                    Country = Find(dimensions, reader.GetInt64(2), DimensionKind.Country).Source,
                    Place = Find(dimensions, reader.GetInt64(3), Dimension.Place(member.Base)).Source,
                    FobCents = reader.GetInt64(4),
                    FreightCents = reader.IsDBNull(5) ? null : reader.GetInt64(5),
                    InsuranceCents = reader.IsDBNull(6) ? null : reader.GetInt64(6),
                    Kg = reader.GetInt64(7),
                };
                digest.Add(fact.Identity, fact);
            }

            if (rows != member.Rows || digest.Finish() != member.Digest)
            {
                throw new StagingIntegrityException($"A partição de {member.Month} está incompleta ou foi alterada.");
            }
        }
    }

    private static Dimension Find(Dictionary<long, Dimension> dimensions, long id, DimensionKind kind) =>
        dimensions.TryGetValue(id, out var dimension) && dimension.Kind == kind
            ? dimension
            : throw new StagingIntegrityException("Um registro referencia uma identificação ausente ou de outro tipo.");

    private static Dictionary<long, Dimension> LoadVerifiedDimensions(SqliteConnection connection)
    {
        var dimensions = new Dictionary<long, Dimension>();
        using var command = connection.Command("SELECT id, kind, code, source, display, search_key FROM dimensions");
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var dimension = new Dimension((DimensionKind)reader.GetInt32(1), reader.GetString(2), reader.GetString(3));

            // Um rótulo derivado divergente é omitido: só falha se algum fato conferido o utilizar.
            var display = dimension.Display;
            if (display == reader.GetString(4) && dimension.SearchKey(display) == reader.GetString(5))
            {
                dimensions[reader.GetInt64(0)] = dimension;
            }
        }

        return dimensions;
    }
}
