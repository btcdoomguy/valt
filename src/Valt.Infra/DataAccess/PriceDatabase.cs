using System.ComponentModel;
using System.Runtime.CompilerServices;
using LiteDB;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Infra.DataAccess.LiteDBMappers;
using Valt.Infra.Kernel;
using Valt.App.Kernel.Notifications;
using Valt.Infra.Crawlers.Indicators;
using Valt.Infra.Modules.DataSources.Bitcoin;
using Valt.Infra.Modules.DataSources.Fiat;

namespace Valt.Infra.DataAccess;

internal sealed class PriceDatabase : IPriceDatabase
{
    private readonly IClock _clock;
    private readonly INotificationPublisher _publisher;
    private readonly Lock _writeLock = new();
    private LiteDatabase? _database;
    private bool _inMemoryDb = true;
    private string? _filePath;
    public bool HasDatabaseOpen => _database != null;


    public PriceDatabase(IClock clock, INotificationPublisher publisher)
    {
        _clock = clock;
        _publisher = publisher;
    }
    
    public bool DatabaseFileExists()
    {
        var filePath = Path.Combine(ValtEnvironment.AppDataPath, "prices.db");
        
        return File.Exists(filePath);
    }
    
    public void OpenDatabase()
    {
        if (HasDatabaseOpen)
            throw new InvalidOperationException("A price database is already open.");

        var filePath = Path.Combine(ValtEnvironment.AppDataPath, "prices.db");
        var connectionString = new ConnectionString(filePath) { Connection = ConnectionType.Direct };

        _database = new LiteDatabase(connectionString, CreateMapper());
        _filePath = filePath;
        _inMemoryDb = false;

        EnsureIndexes();
        OnPropertyChanged(nameof(HasDatabaseOpen));
    }

    public void OpenInMemoryDatabase(Stream stream)
    {
        if (HasDatabaseOpen)
            throw new InvalidOperationException("A price database is already open.");

        _database = new LiteDatabase(stream, CreateMapper());
        _filePath = null;
        _inMemoryDb = true;

        EnsureIndexes();
        OnPropertyChanged(nameof(HasDatabaseOpen));
    }

    public void CloseDatabase()
    {
        if (_database != null && !_inMemoryDb)
        {
            // Checkpoint to merge -log.db into main .db file before closing
            lock (_writeLock)
            {
                _database.Checkpoint();
            }
        }
        _database?.Dispose();
        _database = null;
        _filePath = null;
        _inMemoryDb = true;
        OnPropertyChanged(nameof(HasDatabaseOpen));
    }

    public void Checkpoint()
    {
        if (_database != null && !_inMemoryDb)
        {
            lock (_writeLock)
            {
                _database.Checkpoint();
            }
        }
    }

    private BsonMapper CreateMapper()
    {
        var mapper = new BsonMapper();
        DateOnlyMapper.Register(mapper);
        DateTimeMapper.Register(mapper);
        return mapper;
    }

    private LiteDatabase GetOpenDatabase()
    {
        if (!HasDatabaseOpen || _database is null)
            throw new InvalidOperationException("Open a database first.");
        return _database;
    }

    private void EnsureIndexes()
    {
        var bitcoin = GetOpenDatabase().GetCollection<BitcoinDataEntity>("datasource_bitcoin");
        bitcoin.EnsureIndex(x => x.Date);

        var fiat = GetOpenDatabase().GetCollection<FiatDataEntity>("datasource_fiat");
        fiat.EnsureIndex(x => x.Date);
        fiat.EnsureIndex(x => x.Currency);
        fiat.EnsureIndex("idx_fiat_currency_date", x => new { x.Currency, x.Date });
    }

    #region DataSource module

    public ILiteCollection<BitcoinDataEntity> GetBitcoinData()
    {
        return GetOpenDatabase().GetCollection<BitcoinDataEntity>("datasource_bitcoin");
    }

    public ILiteCollection<FiatDataEntity> GetFiatData()
    {
        return GetOpenDatabase().GetCollection<FiatDataEntity>("datasource_fiat");
    }

    public ILiteCollection<IndicatorSnapshotEntity> GetIndicators()
    {
        var db = GetOpenDatabase();
        return db.GetCollection<IndicatorSnapshotEntity>("indicators");
    }

    public int GetVersion()
    {
        var db = GetOpenDatabase();
        var collection = db.GetCollection("_config");
        var doc = collection.FindById("version");
        return doc?["value"].AsInt32 ?? 0;
    }

    public void SetVersion(int version)
    {
        lock (_writeLock)
        {
            var db = GetOpenDatabase();
            var collection = db.GetCollection("_config");
            var doc = new LiteDB.BsonDocument
            {
                ["_id"] = "version",
                ["value"] = version
            };
            collection.Upsert(doc);
        }
    }

    public void BeginTransaction()
    {
        lock (_writeLock)
        {
            GetOpenDatabase().BeginTrans();
        }
    }

    public void CommitTransaction()
    {
        lock (_writeLock)
        {
            GetOpenDatabase().Commit();
        }
    }

    public void RollbackTransaction()
    {
        lock (_writeLock)
        {
            GetOpenDatabase().Rollback();
        }
    }

    public int RemoveDuplicateEntries()
    {
        var totalRemoved = 0;

        lock (_writeLock)
        {
            // Remove duplicate bitcoin entries (keep one per date)
            var btcCollection = GetBitcoinData();
            var btcDuplicates = btcCollection.FindAll()
                .GroupBy(x => DateOnly.FromDateTime(x.Date.ToUniversalTime()))
                .Where(g => g.Count() > 1)
                .SelectMany(g => g.OrderByDescending(e => e.Id).Skip(1))
                .Select(e => e.Id)
                .ToList();

            foreach (var id in btcDuplicates)
            {
                btcCollection.Delete(id);
                totalRemoved++;
            }

            // Remove duplicate fiat entries (keep one per date+currency)
            var fiatCollection = GetFiatData();
            var fiatDuplicates = fiatCollection.FindAll()
                .GroupBy(x => (DateOnly.FromDateTime(x.Date.ToUniversalTime()), x.Currency))
                .Where(g => g.Count() > 1)
                .SelectMany(g => g.OrderByDescending(e => e.Id).Skip(1))
                .Select(e => e.Id)
                .ToList();

            foreach (var id in fiatDuplicates)
            {
                fiatCollection.Delete(id);
                totalRemoved++;
            }

            if (totalRemoved > 0)
                Checkpoint();
        }

        return totalRemoved;
    }

    public bool HasPriceData()
    {
        var db = GetOpenDatabase();
        var btcCollection = db.GetCollection<BitcoinDataEntity>("datasource_bitcoin");
        var fiatCollection = db.GetCollection<FiatDataEntity>("datasource_fiat");

        return btcCollection.Count() > 0 || fiatCollection.Count() > 0;
    }

    #endregion
    
    public void Dispose()
    {
        CloseDatabase();
        OnPropertyChanged(nameof(HasDatabaseOpen));
    }

    #region INotifyPropertyChanged

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    #endregion
}
