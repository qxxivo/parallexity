using System.Text.Json;

namespace PhoneRemote;

public record PcScenario(string Id,string Name,string Summary);
public record ScenarioRequest(string Id);
public record ScenarioResult(bool Done,int Completed,int Total,string? Error=null);
internal record ScenarioStep(string Action,string? FavoriteId=null,int? Volume=null,bool? Enabled=null,int? Minutes=null);
internal record SavedScenario(string Id,string Name,ScenarioStep[] Steps);

internal sealed class ScenarioStore
{
    private readonly object sync=new();
    private readonly string file;
    private List<SavedScenario> items=new();
    internal ScenarioStore(string folder)
    {
        file=Path.Combine(folder,"scenarios.json");
        if(File.Exists(file))try{items=JsonSerializer.Deserialize<List<SavedScenario>>(File.ReadAllText(file))?.Where(Valid).Take(8).ToList()??new();}catch(JsonException){}
    }
    internal SavedScenario[] Items {get{lock(sync)return items.Select(item=>item with{Steps=item.Steps.ToArray()}).ToArray();}}
    internal static bool Valid(SavedScenario item)
    {
        if(item is null||!Guid.TryParseExact(item.Id,"N",out _)||string.IsNullOrWhiteSpace(item.Name)||item.Name.Length>40||item.Name.Any(char.IsControl)||item.Steps is not {Length:>=1 and <=5})return false;
        var ranks=new List<int>();
        foreach(var step in item.Steps)
        {
            if(step is null)return false;
            var valid=step.Action switch
            {
                "launch"=>Guid.TryParseExact(step.FavoriteId,"N",out _)&&step.Volume is null&&step.Enabled is null&&step.Minutes is null,
                "volume"=>step.Volume is >=0 and <=100&&step.FavoriteId is null&&step.Enabled is null&&step.Minutes is null,
                "viewing"=>step.Enabled is not null&&step.FavoriteId is null&&step.Volume is null&&step.Minutes is null,
                "timer-screen"=>step.Minutes is >=1 and <=240&&step.FavoriteId is null&&step.Volume is null&&step.Enabled is null,
                "display-off"=>step.FavoriteId is null&&step.Volume is null&&step.Enabled is null&&step.Minutes is null,
                _=>false
            };
            if(!valid)return false;
            ranks.Add(step.Action switch{"launch"=>0,"volume"=>1,"viewing"=>2,"timer-screen"=>3,_=>4});
        }
        return ranks.Distinct().Count()==ranks.Count&&ranks.SequenceEqual(ranks.Order())&&
            (!item.Steps.Any(step=>step.Action=="display-off")||!item.Steps.Any(step=>step.Action=="timer-screen"||step.Action=="viewing"&&step.Enabled==true));
    }
    internal void Add(string name,ScenarioStep[] steps)
    {
        var item=new SavedScenario(Guid.NewGuid().ToString("N"),name.Trim(),steps.ToArray());
        if(!Valid(item))throw new ArgumentException("Введи название до 40 символов и выбери действия. Таймер и немедленное выключение экрана нельзя совмещать.");
        lock(sync){if(items.Count>=8)throw new InvalidOperationException("Можно сохранить до 8 сценариев.");var next=items.Append(item).ToList();Save(next);items=next;}
    }
    internal void Remove(string id){lock(sync){var next=items.Where(item=>item.Id!=id).ToList();Save(next);items=next;}}
    internal void Update(string id,string name,ScenarioStep[] steps)
    {
        var item=new SavedScenario(id,name.Trim(),steps.ToArray());
        if(!Valid(item))throw new ArgumentException("Проверь название и действия сценария.");
        lock(sync){var index=items.FindIndex(existing=>existing.Id==id);if(index<0)throw new InvalidOperationException("Сценарий больше не существует.");var next=items.ToList();next[index]=item;Save(next);items=next;}
    }
    private void Save(List<SavedScenario> next){Directory.CreateDirectory(Path.GetDirectoryName(file)!);File.WriteAllText(file+".new",JsonSerializer.Serialize(next));File.Move(file+".new",file,true);}
    internal PcScenario[] Catalog=>Items.Select(item=>new PcScenario(item.Id,item.Name,string.Join(" · ",item.Steps.Select(step=>step.Action switch
    {"launch"=>"Открыть избранное","volume"=>$"Звук {step.Volume}%","viewing"=>step.Enabled==true?"Режим просмотра":"Обычный режим","timer-screen"=>$"Экран через {step.Minutes} мин",_=>"Погасить экран"})))).ToArray();
}

internal sealed class ScenarioRunner
{
    internal ScenarioStore Store {get;}
    private readonly Func<string,bool> trusted,favoriteExists;
    private readonly Func<ScenarioStep,string,Task<bool>> execute;
    private readonly Func<DateTimeOffset> now;
    private readonly SemaphoreSlim gate=new(1,1);
    private DateTimeOffset lastRun;
    private volatile bool stopped;
    internal void Stop()=>stopped=true;
    internal void Resume()=>stopped=false;
    internal ScenarioRunner(ScenarioStore store,Func<string,bool> trusted,Func<string,bool> favoriteExists,Func<ScenarioStep,string,Task<bool>> execute,Func<DateTimeOffset>? clock=null)
    {Store=store;this.trusted=trusted;this.favoriteExists=favoriteExists;this.execute=execute;now=clock??(()=>DateTimeOffset.UtcNow);}
    internal async Task<ScenarioResult> RunAsync(string id,string owner)
    {
        if(!await gate.WaitAsync(0))return new(false,0,0,"Другой сценарий ещё выполняется. Подожди его завершения.");
        var completed=0;var total=0;
        try
        {
            if(stopped)return new(false,0,0,"Приложение ПК завершает работу. Сценарий не запущен.");
            if(!trusted(owner))return new(false,0,0,"Телефон больше не подключён к ПК.");
            var scenario=Store.Items.FirstOrDefault(item=>item.Id==id);
            if(scenario is null||!ScenarioStore.Valid(scenario))return new(false,0,0,"Сценарий удалён или недоступен. Проверь его на ПК.");
            total=scenario.Steps.Length;
            if(scenario.Steps.Any(step=>step.Action=="launch"&&!favoriteExists(step.FavoriteId!)))return new(false,0,total,"Ярлык сценария удалён. Настрой сценарий заново на ПК.");
            if(now()-lastRun<TimeSpan.FromSeconds(2))return new(false,0,total,"Подожди пару секунд перед повторным запуском.");
            lastRun=now();
            foreach(var step in scenario.Steps)
            {
                if(stopped)return new(false,completed,total,"Приложение ПК завершает работу. Остальные шаги отменены.");
                if(!trusted(owner))return new(false,completed,total,"Связь с телефоном отозвана. Сценарий остановлен.");
                if(!await execute(step,owner))return new(false,completed,total,$"Шаг {completed+1} не выполнен. Уже выполнено: {completed} из {total}. Проверь ПК.");
                completed++;
            }
            return new(true,completed,total);
        }
        catch{return new(false,completed,total,$"Сценарий остановлен. Выполнено: {completed} из {total}. Проверь ПК.");}
        finally{gate.Release();}
    }
}
