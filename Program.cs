using ConsoleUtils;
using Flags;
using TUI;
namespace Test
{
    public static class Program
    {
        public static void Main(string[] args)
        {
            FlagContext flags = new()
            {
                Prefix = "-"
            };

            bool help = false;
            flags.AddFlag("help", "Prints this menu", h => help = h);

            string basePath = "";
            flags.AddString("path", basePath, "the path to the vault", v => basePath = v);

            if (!flags.Parse(args))
            {
                flags.PrintError();
                return;
            }

            if (help)
            {
                flags.PrintOptions();
                return;
            }

            if (string.IsNullOrEmpty(basePath) || !Directory.Exists(basePath))
            {
                Console.WriteLine("Vault not found");
                return;
            }

            NoteManager manager = new(basePath);
            manager.Run();
        }
    }

    public class NoteManager(string basePath)
    {
        private readonly string BasePath = basePath;
        private readonly Stack<string> paths = [];

        public string CurrentPath => paths.Count == 0 ? BasePath : paths.Peek();
        public bool Running { get; private set; } = true;

        public event EventHandler? OnStart;
        public event EventHandler? OnStop;

        private MenuManager menuManager = null!;

        public void Run()
        {
            Setup();
            OnStart?.Invoke(this, EventArgs.Empty);
            while (Running)
            {
                Console.Clear();
                menuManager.Tick();
            }
            OnStop?.Invoke(this, EventArgs.Empty);
        }

        private void Setup()
        {
            PagedMenu menu =
                new PagedMenuBuilder()
                    .AddItem(new PagedItem("Select Folder", _ => SelectFolder()))
                    .AddItem(new PagedItem("Select Note", _ => SelectNote()))
                    .AddItem(new PagedItem("Create Note", _ => CreateNote()))
                    .AddItem(new PagedItem("Find Note", _ => FindNote()))
                    .Build();

            menuManager = new MenuManager(menu);
            menuManager.QuitSignal += (_, _) => Stop();
        }

        private void Stop()
        {
            Running = false;
            Cursor.Show();
        }

        private void OpenNote(string path)
        {
            Console.Clear();
            using StreamReader sr = new(path);

            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                Console.WriteLine(line);
            }

            Console.Write($">>>");
            _ = Console.ReadKey(true);
            _ = paths.Pop();
            menuManager.Back();
        }

        private void SelectFolder()
        {
            PagedMenuBuilder builder = new();

            foreach (string path in Directory.GetDirectories(CurrentPath).Order())
            {
                string name = Path.GetDirectoryName(path) ?? "";
                builder.AddItem($"{name}/", _ => { paths.Push(path); SelectFolder(); });
            }

            menuManager.Next(builder.Build());
        }

        private void SelectNote()
        {
            PagedMenuBuilder builder = new();

            foreach (string path in Directory.GetFiles(CurrentPath).Order())
            {
                string name = Path.GetFileName(path) ?? "";
                builder.AddItem($"{name}", _ => { SelectNoteAction(path); });
            }

            menuManager.Next(builder.Build());
        }

        private void SelectNoteAction(string path)
        {
            PagedMenuBuilder builder = new PagedMenuBuilder()
                .AddItem("Open", _ => OpenNote(path))
                .AddItem("Remove", _ => RemoveNote(path));

            menuManager.Next(builder.Build());
        }

        private void CreateNote()
        {
            Console.Clear();
            Console.Write("Enter note name:\n>>> ");
            string name = Console.ReadLine() ?? "";

            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            string path = Path.Join(CurrentPath, name);
            if (File.Exists(path))
            {
                Console.Write("Note already exists\nPress any key to continue\n>>> ");
                Console.ReadKey(true);
                CreateNote();
                return;
            }

            Console.Write("Enter note text\n>>> ");
            Cursor.Show();
            string text = Console.ReadLine() ?? "";
            Cursor.Hide();

            {
                using StreamWriter sw = new(path);
                sw.Write(text);
                sw.Flush();
            }

            return;
        }

        private void RemoveNote(string path)
        {
            Console.Clear();
            File.Delete(path);
            Console.Write("Note removed\n>>> ");
            Console.ReadKey(true);

            menuManager.Main();
        }

        private void FindNote()
        {
            Console.Clear();
            Console.Write("Enter name:\n>>> ");
            string text = Console.ReadLine() ?? "";

            PagedMenuBuilder builder = new();

            foreach (string path in Directory.GetFiles(CurrentPath)
                                             .Select(p => (path: p, name: Path.GetFileName(p)))
                                             .Where(p => p.name.Contains(text, StringComparison.InvariantCultureIgnoreCase))
                                             .OrderBy(p => p.name)
                                             .Select(p => p.path))
            {
                string name = Path.GetFileName(path) ?? "";
                builder.AddItem($"{name}", _ => { SelectNoteAction(path); });
            }

            menuManager.Next(builder.Build());
        }
    }
}
