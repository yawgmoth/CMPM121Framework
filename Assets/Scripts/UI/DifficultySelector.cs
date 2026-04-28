using UnityEngine;
using Newtonsoft.Json.Linq;

public class DifficultySelector : MonoBehaviour
{
    public GameObject buttonPrefab;
    public EnemySpawner spawner;

    void Start()
    {
        if (spawner == null)
        {
            spawner = Object.FindFirstObjectByType<EnemySpawner>();
        }

        TextAsset levelsJson = Resources.Load<TextAsset>("levels");
        if (levelsJson == null)
        {
            Debug.LogError("DifficultySelector: Could not find levels.json in Resources folder!");
            return;
        }

        JArray levels = JArray.Parse(levelsJson.text);

        float spacing = 80f;
        float startY = (levels.Count - 1) * spacing / 2f;

        for (int i = 0; i < levels.Count; i++)
        {
            string levelName = levels[i]["name"].ToString();

            GameObject btn = Instantiate(buttonPrefab, transform);
            btn.transform.localPosition = new Vector3(0, startY - i * spacing, 0);

            MenuSelectorController ctrl = btn.GetComponent<MenuSelectorController>();
            ctrl.spawner = spawner;
            ctrl.SetLevel(levelName);
        }
    }
}
