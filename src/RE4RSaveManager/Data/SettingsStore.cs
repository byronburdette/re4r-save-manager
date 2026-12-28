namespace RE4RSaveManager;

sealed class SettingsStore(string root, Settings initial)
{
    public Settings Current { get; private set; } = initial;

    public void Save(Settings next)
    {
        next.Save(root);
        Current = next;
    }
}
