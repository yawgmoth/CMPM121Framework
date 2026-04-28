using System.Collections.Generic;
using Newtonsoft.Json;

[System.Serializable]
public class EnemyDef
{
    public string name;
    public int sprite;
    public float hp;
    public float speed;
    public float damage;
}

[System.Serializable]
public class SpawnDef
{
    public string enemy;
    public string count;
    public string hp = "base";
    public string speed = "base";
    public string damage = "base";
    public string delay = "2";
    public List<int> sequence = new List<int> { 1 };
    public string location = "random";
}

[System.Serializable]
public class LevelDef
{
    public string name;
    public int waves = -1;
    public List<SpawnDef> spawns;
}
