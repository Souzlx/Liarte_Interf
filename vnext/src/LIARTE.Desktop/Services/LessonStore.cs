using System.Text.Json;
using LIARTE.Modules.Assistant.Application;
using LIARTE.Modules.Assistant.Domain;

namespace LIARTE.Desktop.Services;

/// <summary>O que o Assistente aprendeu neste perfil. Fica só neste computador.</summary>
public sealed class LessonStore(string path) : ILessonStore
{
    public Lessons Load()
    {
        try
        {
            if (!File.Exists(path))
            {
                return Lessons.None;
            }

            var saved = JsonSerializer.Deserialize<Lessons>(File.ReadAllBytes(path)) ?? Lessons.None;
            return new Lessons
            {
                Corrections = [.. (saved.Corrections ?? []).Where(IsUsable).TakeLast(Lessons.MaximumLessons)],
                Liked = [.. (saved.Liked ?? []).Where(IsUsable).Take(Lessons.MaximumLiked)],
                Manner = (saved.Manner ?? Manner.Unknown).Checked(),
            };
        }
        catch (JsonException)
        {
            // Guarda o arquivo ilegível: a próxima lição não pode apagar as anteriores sem deixar cópia.
            File.Move(path, path + ".ilegivel", overwrite: true);
            return Lessons.None;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Lessons.None;
        }
    }

    public void Save(Lessons lessons) => AtomicFile.Write(path, JsonSerializer.SerializeToUtf8Bytes(lessons));

    private static bool IsUsable(Lesson? lesson) => lesson is not null && IsUsable(lesson.Said) && IsUsable(lesson.Meaning);

    private static bool IsUsable(string? text) => !string.IsNullOrWhiteSpace(text) && text.Length <= QuestionReader.MaximumLength;
}
