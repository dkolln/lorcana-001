using Lorcana_001.Models;

namespace Lorcana_001.Services
{
    /// <summary>
    /// The task list in App_Data/todo.json.
    /// </summary>
    public class TodoService
    {
        private readonly string _filePath;
        private readonly SemaphoreSlim _lock = new(1, 1);

        public TodoService(IWebHostEnvironment env)
        {
            _filePath = env.PrivateFile("todo.json");
        }

        // Each call returns the list as it now stands

        public Task<List<TodoItem>> GetAllAsync() => ApplyAsync(null);

        public Task<List<TodoItem>> AddAsync(string title) => ApplyAsync(items =>
            items.Add(new TodoItem { Id = Guid.NewGuid().ToString("N"), Title = title.Trim() }));

        public Task<List<TodoItem>> SetDoneAsync(string id, bool done) => ApplyAsync(items =>
        {
            var item = items.FirstOrDefault(i => i.Id == id);
            if (item != null) item.Done = done;
        });

        public Task<List<TodoItem>> RemoveAsync(string id) => ApplyAsync(items => items.RemoveAll(i => i.Id == id));

        private async Task<List<TodoItem>> ApplyAsync(Action<List<TodoItem>>? change)
        {
            await _lock.WaitAsync();
            try
            {
                var items = await JsonStore.ReadAsync<List<TodoItem>>(_filePath);
                if (change != null)
                {
                    change(items);
                    await JsonStore.WriteAsync(_filePath, items);
                }
                return items;
            }
            finally
            {
                _lock.Release();
            }
        }
    }
}
