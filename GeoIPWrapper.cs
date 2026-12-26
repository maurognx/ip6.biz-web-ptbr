using MaxMind.Db;
using MaxMind.GeoIP2;

namespace ip6.biz_web;

public class GeoIPWrapper
{
	private DatabaseReader _country;
	private DatabaseReader _asn;

	public IGeoIP2DatabaseReader Country => _country;
	public IGeoIP2DatabaseReader Asn     => _asn;

	private readonly FileSystemWatcher _watcher;

	private readonly string _countryDbPath;
	private readonly string _asnDbPath;

	private readonly ILogger _logger;

	private readonly Lock _lock;

	public GeoIPWrapper(ILogger logger, string path, string countryDbFilename, string asnDbFilename)
	{
		_logger = logger;
		_lock   = new Lock();

		_countryDbPath = Path.Combine(path, countryDbFilename);
		_asnDbPath     = Path.Combine(path, asnDbFilename);

		_country = new DatabaseReader(_countryDbPath, FileAccessMode.Memory);
		_asn     = new DatabaseReader(_asnDbPath, FileAccessMode.Memory);

		_watcher = new FileSystemWatcher(path, "*.mmdb")
		{
			NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.CreationTime | NotifyFilters.FileName
		};

		_watcher.Changed += RecreateDbReaderInstances;
		_watcher.Created += RecreateDbReaderInstances;
		_watcher.Renamed += RecreateDbReaderInstances;

		_watcher.EnableRaisingEvents = true;
	}

	private void RecreateDbReaderInstances(object? sender, FileSystemEventArgs? e)
	{
		_logger.LogInformation("Database file {e} was modified, flushing cache...", e?.FullPath);

		lock (_lock)
		{
			var oldCountry = _country;
			var oldAsn     = _asn;

			_country = new DatabaseReader(_countryDbPath, FileAccessMode.Memory);
			_asn     = new DatabaseReader(_asnDbPath, FileAccessMode.Memory);

			oldCountry.Dispose();
			oldAsn.Dispose();
		}
	}
}
