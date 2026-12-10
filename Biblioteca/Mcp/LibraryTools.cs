using Biblioteca.Models;
using System.ComponentModel;
using Biblioteca.Services;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;

public record BookInfo(int Id, string Title, string? Author, string? Genre, int Year, decimal Price);

public record BookDetails(int Id, string Title, string? Author, string? Genre, int Year,
                          decimal Price, string? Description, int Orders);

[McpServerToolType]
public class LibraryTools
{
    [McpServerTool(Name = "search_books", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("Cauta carti in catalogul Bibliotecii dupa un cuvant din titlu sau din numele autorului. " +
                 "Intoarce cel mult 10 carti, cu ID, titlu, autor, gen, an si pret. " +
                 "Exemple de întrebări: „Aveți «Moromeții»?”, „Ce titluri de Camil Petrescu sunt în catalog?”, " +
                 "„Căutați-mi ceva de Tolkien.”")]
    public static async Task<List<BookInfo>> SearchBooks(
        LibraryContext db,
        [Description("Cuvantul cautat, de exemplu 'Rebreanu' sau 'Ion'.")] string query,
        CancellationToken ct)
    {
        var q = query.Trim();
        return await db.Book.AsNoTracking()
            .Where(b => b.Title.Contains(q)
                     || (b.Author != null && (b.Author.LastName.Contains(q) || b.Author.FirstName.Contains(q))))
            .OrderBy(b => b.Title)
            .Take(10)
            .Select(b => new BookInfo(b.ID, b.Title,
                b.Author == null ? null : b.Author.FirstName + " " + b.Author.LastName,
                b.Genre == null ? null : b.Genre.Name,
                b.Year, b.Price))
            .ToListAsync(ct);
    }

    [McpServerTool(Name = "get_book_details", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("Intoarce detaliile unei carti dupa ID: autor, gen, an, pret, descriere si numarul de comenzi. " +
                 "Daca nu stii ID-ul, cauta intai cartea cu search_books. " +
                 "Exemple de întrebări: „Ce preț are cartea 14?”, „Despre ce este cartea cu ID-ul 20?”, " +
                 "„De câte ori a fost comandată cartea 5?”")]
    public static async Task<BookDetails?> GetBookDetails(
        LibraryContext db,
        [Description("ID-ul cartii din catalog.")] int bookId,
        CancellationToken ct)
    {
        return await db.Book.AsNoTracking()
            .Where(b => b.ID == bookId)
            .Select(b => new BookDetails(b.ID, b.Title,
                b.Author == null ? null : b.Author.FirstName + " " + b.Author.LastName,
                b.Genre == null ? null : b.Genre.Name,
                b.Year, b.Price, b.Description, b.Orders.Count()))
            .FirstOrDefaultAsync(ct);
    }

    [McpServerTool(Name = "recommend_books", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("Recomandă carti unui cititor, dupa evaluarile lui (modelul ML.NET al Bibliotecii). " +
                 "Pentru un cititor fara evaluari intoarce cele mai bine evaluate carti (Fallback = true). " +
                 "Exemple de întrebări: „Sunt cititorul 88, ce-mi recomanzi?”, „Ce cărți i s-ar potrivi cititorului 150?”, " +
                 "„Am ID-ul de cititor 12 și nu știu ce să citesc.”")]
    public static async Task<List<RecommendationDto>> RecommendBooks(
        RecommendationService recs,
        [Description("ID-ul cititorului (ReaderId).")] int readerId,
        [Description("Câte recomandări (1–10). Implicit 5.")] int top = 5,
        CancellationToken ct = default)
    {
        return await recs.RecommendAsync(readerId, Math.Clamp(top, 1, 10), "R2", ct);
    }

    [McpServerTool(Name = "top_books_by_price", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("Intoarce cele mai scumpe sau cele mai ieftine carti din catalog.")]
    public static async Task<List<BookInfo>> TopBooksByPrice(
        LibraryContext db,
        [Description("true = cele mai scumpe; false = cele mai ieftine.")] bool mostExpensive,
        [Description("Câte cărți (1–10). Implicit 3.")] int top = 3,
        CancellationToken ct = default)
    {
        var books = db.Book.AsNoTracking();
        books = mostExpensive ? books.OrderByDescending(b => b.Price) : books.OrderBy(b => b.Price);
        return await books.Take(Math.Clamp(top, 1, 10))
            .Select(b => new BookInfo(b.ID, b.Title,
                b.Author == null ? null : b.Author.FirstName + " " + b.Author.LastName,
                b.Genre == null ? null : b.Genre.Name, b.Year, b.Price))
            .ToListAsync(ct);
    }

    [McpServerTool(Name = "books_by_author", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("Întoarce cărțile din catalog ale unui autor, căutat după nume.")]
    public static async Task<List<BookInfo>> BooksByAuthor(
        LibraryContext db,
        [Description("Numele complet sau o parte din numele autorului, de exemplu Rebreanu.")] string authorName,
        CancellationToken ct)
    {
        var name = authorName.Trim();
        if (name.Length == 0)
            return [];

        var reversedName = string.Join(" ", name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Reverse());
        return await db.Book.AsNoTracking()
            .Where(b => b.Author != null &&
                ((b.Author.FirstName + " " + b.Author.LastName).Contains(name) ||
                 (b.Author.FirstName + " " + b.Author.LastName).Contains(reversedName)))
            .OrderBy(b => b.Title)
            .Select(b => new BookInfo(b.ID, b.Title,
                b.Author == null ? null : b.Author.FirstName + " " + b.Author.LastName,
                b.Genre == null ? null : b.Genre.Name,
                b.Year, b.Price))
            .ToListAsync(ct);
    }

    // Proiect · tool nou, descris în stilul câștigător (C3): ce face + ce întoarce + exemple de întrebări.
    [McpServerTool(Name = "books_by_genre", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("Intoarce cartile din catalog care au un anumit gen (de exemplu SF, poezie, istorie, roman polițist). " +
                 "Intoarce cel mult 10 carti, cu ID, titlu, autor, gen, an si pret. " +
                 "Exemple de întrebări: „Ce cărți fantasy aveți?”, „Arătați-mi câteva romane de dragoste.”, " +
                 "„Ce aveți la genul biografie?”")]
    public static async Task<List<BookInfo>> BooksByGenre(
        LibraryContext db,
        [Description("Genul cautat, de exemplu 'SF', 'Poezie' sau 'Istorie'.")] string genre,
        CancellationToken ct)
    {
        var g = genre.Trim();
        if (g.Length == 0)
            return [];

        return await db.Book.AsNoTracking()
            .Where(b => b.Genre != null && b.Genre.Name.Contains(g))
            .OrderBy(b => b.Title)
            .Take(10)
            .Select(b => new BookInfo(b.ID, b.Title,
                b.Author == null ? null : b.Author.FirstName + " " + b.Author.LastName,
                b.Genre == null ? null : b.Genre.Name,
                b.Year, b.Price))
            .ToListAsync(ct);
    }
}
