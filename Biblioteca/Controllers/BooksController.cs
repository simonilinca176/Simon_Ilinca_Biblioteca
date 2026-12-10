using Microsoft.Extensions.ML;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;
using System.Diagnostics;

public class BooksController : Controller
{
    public record SuggestGenreRequest(string? Description);

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SuggestGenre([FromBody] SuggestGenreRequest? request,
        [FromServices] PredictionEnginePool<BookText, GenrePrediction> pool)
    {
        if (string.IsNullOrWhiteSpace(request?.Description))
            return BadRequest("Descrierea este goală.");

        var result = pool.Predict("GenreClassifier", new BookText { Description = request.Description });
        return Json(new { genre = result.Genre, confidence = result.Score.Max() });
    }

    private readonly LibraryContext _context;
    private readonly ILogger<BooksController> _logger;
    private readonly DocumentIndex _index;

    public BooksController(LibraryContext context, ILogger<BooksController> logger, DocumentIndex index)
    {
        _context = context;
        _logger = logger;
        _index = index;
    }

    // GET: Books
    public async Task<IActionResult> Index(
        string? sortOrder,
        string? currentFilter,
        string? searchString,
        int? pageNumber,
        int? authorID)
    {
        var sw = Stopwatch.StartNew();

        ViewData["CurrentSort"] = sortOrder;

        ViewData["TitleSortParm"] =
            sortOrder == "title" ? "title_desc" : "title";

        ViewData["PriceSortParm"] =
            sortOrder == "price" ? "price_desc" : "price";

        ViewData["AuthorSortParm"] =
            sortOrder == "author" ? "author_desc" : "author";

        if (searchString != null)
        {
            pageNumber = 1;
        }
        else
        {
            searchString = currentFilter;
        }

        ViewData["CurrentFilter"] = searchString;
        ViewData["CurrentAuthor"] = authorID;

        ViewData["AuthorID"] = new SelectList(
            await _context.Author
                .AsNoTracking()
                .OrderBy(a => a.LastName)
                .ToListAsync(),
            "ID",
            "FullName",
            authorID);

        var books = _context.Book.AsNoTracking();

        if (!string.IsNullOrEmpty(searchString))
        {
            books = books.Where(b => b.Title.Contains(searchString));
        }

        // V3 - Filtrare dupa autor
        if (authorID.HasValue)
        {
            books = books.Where(b => b.AuthorID == authorID.Value);
        }

        books = sortOrder switch
        {
            "title" => books.OrderBy(b => b.Title)
                            .ThenBy(b => b.ID),

            "title_desc" => books.OrderByDescending(b => b.Title)
                                 .ThenBy(b => b.ID),

            "price" => books.OrderBy(b => b.Price)
                            .ThenBy(b => b.ID),

            "price_desc" => books.OrderByDescending(b => b.Price)
                                 .ThenBy(b => b.ID),

            "author" => books.OrderBy(b => b.Author!.LastName)
                             .ThenBy(b => b.Author!.FirstName)
                             .ThenBy(b => b.ID),

            "author_desc" => books.OrderByDescending(b => b.Author!.LastName)
                                  .ThenByDescending(b => b.Author!.FirstName)
                                  .ThenBy(b => b.ID),

            _ => books.OrderByDescending(b => b.Orders.Count())
                      .ThenBy(b => b.ID)
        };

        var rows = books.Select(b => new BookListItem(
            b.ID,
            b.Title,
            b.Author != null
                ? b.Author.FirstName + " " + b.Author.LastName
                : "",
            b.Genre != null ? b.Genre.Name : "",
            b.Price,
            b.Orders.Count()
        ));

        int pageSize = 9;

        var result = await PaginatedList<BookListItem>.CreateAsync(
            rows,
            Math.Max(1, pageNumber ?? 1),
            pageSize);

        _logger.LogInformation("Index: {Ms} ms", sw.ElapsedMilliseconds);

        return View(result);
    }

    // GET: Books/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var book = await _context.Book
            .AsNoTracking()
            .Include(b => b.Author)
            .Include(b => b.Genre)
            .Include(b => b.Orders)
                .ThenInclude(o => o.Customer)
            .FirstOrDefaultAsync(b => b.ID == id);

        if (book == null)
        {
            return NotFound();
        }

        return View(book);
    }

    // GET: Books/Create
    public IActionResult Create()
    {
        LoadLists();

        return View();
    }

    // POST: Books/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Title,Year,Price,Description,AuthorID,GenreID")] Book book)
    {
        if (ModelState.IsValid)
        {
            _context.Add(book);
            await _context.SaveChangesAsync();
            await _index.IndexBookAsync(_context, book.ID);

            return RedirectToAction(nameof(Index));
        }

        LoadLists(book.AuthorID, book.GenreID);

        return View(book);
    }

    // GET: Books/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var book = await _context.Book.FindAsync(id);

        if (book == null)
        {
            return NotFound();
        }

        var vm = new BookEditViewModel
        {
            ID = book.ID,
            Title = book.Title,
            Price = book.Price,
            AuthorID = book.AuthorID,
            GenreID = book.GenreID
        };

        LoadLists(vm.AuthorID, vm.GenreID);

        return View(vm);
    }

    // POST: Books/Edit/5
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BookEditViewModel vm)
    {
        if (id != vm.ID)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            LoadLists(vm.AuthorID, vm.GenreID);

            return View(vm);
        }

        var book = await _context.Book.FindAsync(id);

        if (book == null)
        {
            return NotFound();
        }

        book.Title = vm.Title;
        book.Price = vm.Price;
        book.AuthorID = vm.AuthorID;
        book.GenreID = vm.GenreID;

        await _context.SaveChangesAsync();
        await _index.IndexBookAsync(_context, book.ID);

        return RedirectToAction(nameof(Index));
    }

    private void LoadLists(int? authorID = null, int? genreID = null)
    {
        ViewData["AuthorID"] = new SelectList(
            _context.Author.OrderBy(a => a.LastName).ToList(),
            "ID",
            "FullName",
            authorID);

        ViewData["GenreID"] = new SelectList(
            _context.Genre.OrderBy(g => g.Name).ToList(),
            "ID",
            "Name",
            genreID);
    }

    // GET: Books/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var book = await _context.Book
            .FirstOrDefaultAsync(m => m.ID == id);

        if (book == null)
        {
            return NotFound();
        }

        return View(book);
    }

    // POST: Books/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var book = await _context.Book.FindAsync(id);

        if (book != null)
        {
            _context.Book.Remove(book);
        }

        await _context.SaveChangesAsync();
        if (id is int bookId)
            await _index.RemoveBookAsync(bookId);

        return RedirectToAction(nameof(Index));
    }

    private bool BookExists(int? id)
    {
        return _context.Book.Any(e => e.ID == id);
    }
}
