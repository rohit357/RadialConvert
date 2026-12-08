namespace RadialConvert.Core.Backends;

public static class EncoderSlots
{
    public static async Task<FileStream> AcquireAsync(CancellationToken token, Action queued, string? directory = null)
    {
        directory ??= Path.Combine(Path.GetTempPath(), "RadialConvert-slots");
        Directory.CreateDirectory(directory);
        bool notified = false;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            for (int slot = 0; slot < 2; slot++)
            {
                try { return new FileStream(Path.Combine(directory, slot.ToString()), FileMode.OpenOrCreate,
                    FileAccess.ReadWrite, FileShare.None); }
                catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33) { }
            }
            if (!notified) { queued(); notified = true; }
            await Task.Delay(150, token).ConfigureAwait(false);
        }
    }
}
