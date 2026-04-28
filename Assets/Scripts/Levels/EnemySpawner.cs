using UnityEngine;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;
using System.IO;
using System.Collections.Generic;
using UnityEngine.UI;
using System.Collections;
using System.Linq;

public class EnemySpawner : MonoBehaviour
{
    public Image level_selector;
    public GameObject enemy;
    public SpawnPoint[] SpawnPoints;

    public Dictionary<string, EnemyDef> enemyDefs = new Dictionary<string, EnemyDef>();
    public List<LevelDef> levelDefs = new List<LevelDef>();
    
    private LevelDef currentLevel;
    private int currentWave = 1;
    private int activeSpawners = 0;

    void Awake()
    {
        TextAsset enemiesJson = Resources.Load<TextAsset>("enemies");
        if (enemiesJson != null)
        {
            var enemiesList = JsonConvert.DeserializeObject<List<EnemyDef>>(enemiesJson.text);
            foreach (var e in enemiesList) enemyDefs[e.name] = e;
        }

        TextAsset levelsJson = Resources.Load<TextAsset>("levels");
        if (levelsJson != null)
        {
            levelDefs = JsonConvert.DeserializeObject<List<LevelDef>>(levelsJson.text);
        }
    }

    void Start()
    {
        // Buttons are spawned dynamically by DifficultySelector.cs
    }

    public void StartLevel(string levelname)
    {
        Debug.Log("Starting level: " + levelname);
        level_selector.gameObject.SetActive(false);
        GameManager.Instance.player.GetComponent<PlayerController>().StartLevel();
        
        currentLevel = levelDefs.FirstOrDefault(l => l.name == levelname);
        currentWave = 1;
        
        if (currentLevel != null)
        {
            StartCoroutine(SpawnWave());
        }
    }

    public void NextWave()
    {
        currentWave++;
        StartCoroutine(SpawnWave());
    }

    IEnumerator SpawnWave()
    {
        GameManager.Instance.state = GameManager.GameState.COUNTDOWN;
        GameManager.Instance.countdown = 3;
        for (int i = 3; i > 0; i--)
        {
            yield return new WaitForSeconds(1);
            GameManager.Instance.countdown--;
        }
        GameManager.Instance.state = GameManager.GameState.INWAVE;
        
        activeSpawners = 0;

        foreach (var spawn in currentLevel.spawns)
        {
            activeSpawners++;
            StartCoroutine(SpawnEnemyGroup(spawn));
        }

        // Wait until all spawners are done pushing enemies into the queue
        yield return new WaitWhile(() => activeSpawners > 0);

        // Wait until players kill all spawned enemies
        yield return new WaitWhile(() => GameManager.Instance.enemy_count > 0);
        
        GameManager.Instance.state = GameManager.GameState.WAVEEND;
    }

    private float EvaluateRPN(string expr, float baseVal, float waveVal)
    {
        if (float.TryParse(expr, out float val)) return val;
        
        var dict = new Dictionary<string, float> { { "base", baseVal }, { "wave", waveVal } };
        
        // Use reflection to call RPNEvaluator to avoid strict compile errors if the class name slightly differs
        var asm = System.AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "RPNEvaluator");
        if (asm != null)
        {
            var type = asm.GetTypes().FirstOrDefault(t => t.Name == "Class1" || t.Name == "Evaluator" || t.Name == "RPNEvaluator");
            if (type != null)
            {
                var methods = type.GetMethods().Where(m => m.Name == "Evaluatef" || m.Name == "Evaluate");
                var method = methods.FirstOrDefault(m => 
                    m.GetParameters().Length == 2 && 
                    m.GetParameters()[0].ParameterType == typeof(string) &&
                    (m.GetParameters()[1].ParameterType == typeof(Dictionary<string, float>) || m.GetParameters()[1].ParameterType == typeof(Dictionary<string, int>))
                );

                if (method != null)
                {
                    try
                    {
                        object inst = System.Activator.CreateInstance(type);
                        // Handle float dict vs int dict
                        var parameters = method.GetParameters();
                        if (parameters[1].ParameterType == typeof(Dictionary<string, int>))
                        {
                            var intDict = new Dictionary<string, int> { { "base", (int)baseVal }, { "wave", (int)waveVal } };
                            return System.Convert.ToSingle(method.Invoke(inst, new object[] { expr, intDict }));
                        }
                        return System.Convert.ToSingle(method.Invoke(inst, new object[] { expr, dict }));
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogError("Error during RPNEvaluator execution for expression '" + expr + "': " + (e.InnerException != null ? e.InnerException.Message : e.Message));
                        return baseVal;
                    }
                }
            }
        }
        
        Debug.LogError("Could not properly call RPNEvaluator on expression: " + expr);
        return baseVal;
    }

    IEnumerator SpawnEnemyGroup(SpawnDef spawn)
    {
        EnemyDef def = enemyDefs[spawn.enemy];
        
        int totalCount = (int)EvaluateRPN(spawn.count, 0, currentWave);
        float delay = EvaluateRPN(spawn.delay, 0, currentWave);
        
        int spawnedCount = 0;
        int seqIndex = 0;

        while (spawnedCount < totalCount)
        {
            int numToSpawn = spawn.sequence[seqIndex];
            numToSpawn = Mathf.Min(numToSpawn, totalCount - spawnedCount);

            for (int i = 0; i < numToSpawn; i++)
            {
                DoSpawn(spawn, def);
                spawnedCount++;
            }

            seqIndex = (seqIndex + 1) % spawn.sequence.Count;
            if (spawnedCount < totalCount)
            {
                yield return new WaitForSeconds(delay);
            }
        }

        activeSpawners--;
    }

    private void DoSpawn(SpawnDef spawn, EnemyDef def)
    {
        SpawnPoint spawn_point = GetSpawnPoint(spawn.location);
        Vector2 offset = Random.insideUnitCircle * 1.8f;
        Vector3 initial_position = spawn_point.transform.position + new Vector3(offset.x, offset.y, 0);
        
        GameObject new_enemy = Instantiate(enemy, initial_position, Quaternion.identity);

        new_enemy.GetComponent<SpriteRenderer>().sprite = GameManager.Instance.enemySpriteManager.Get(def.sprite);
        EnemyController en = new_enemy.GetComponent<EnemyController>();
        
        float hp = EvaluateRPN(spawn.hp, def.hp, currentWave);
        float speed = EvaluateRPN(spawn.speed, def.speed, currentWave);
        float damage = EvaluateRPN(spawn.damage, def.damage, currentWave);

        en.hp = new Hittable((int)hp, Hittable.Team.MONSTERS, new_enemy);
        en.speed = (int)speed;
        // en.damage = damage;  // If EnemyController tracks damage, apply it here
        
        GameManager.Instance.AddEnemy(new_enemy);
    }

    private SpawnPoint GetSpawnPoint(string locationStr)
    {
        if (locationStr.StartsWith("random "))
        {
            string color = locationStr.Substring("random ".Length).Trim().ToUpper();
            if (System.Enum.TryParse(color, out SpawnPoint.SpawnName spawnColor))
            {
                var validPoints = SpawnPoints.Where(p => p.kind == spawnColor).ToArray();
                if (validPoints.Length > 0)
                {
                    return validPoints[Random.Range(0, validPoints.Length)];
                }
            }
        }
        return SpawnPoints[Random.Range(0, SpawnPoints.Length)];
    }
}
