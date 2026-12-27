using UnityEngine;
using UnityEngine.SceneManagement;

// Keep authored locations and recipes as the source for routing. Rebuild the
// station list only when the lobby scene is loaded with a new player.
public partial class GameHUD
{
    private Machine[] stations;
    private Transform lobbyPlayer;
    private Machine fabricator;
    private string routeLabel;

    private static bool CanMake(GameManager game, Machine.CraftRecipe recipe)
    {
        if (recipe == null || game.Money < recipe.money) return false;
        if (recipe.ores != null)
            foreach (var cost in recipe.ores)
                if (cost?.ore != null && game.Inventory.Count(cost.ore) < cost.amount) return false;
        return true;
    }

    public Machine LobbyTarget(GameManager game)
    {
        if (SceneManager.GetActiveScene().name != "Lobby") return null;
        if (lobbyPlayer == null)
        {
            lobbyPlayer = PlayerUtil.GetPlayer();
            stations = Object.FindObjectsByType<Machine>();
            fabricator = null;
            foreach (var station in stations)
                if (station.Kind == Machine.MachineType.CraftEquipment) fabricator = station;
        }

        Machine Find(Machine.MachineType kind, string label, string scene = null)
        {
            routeLabel = label;
            foreach (var station in stations)
                if (station != null && station.isActiveAndEnabled && station.Kind == kind &&
                    (scene == null || station.Destination == scene)) return station;
            return null;
        }

        if (!game.TutorialCompleted && !game.TutorialManualOpened) return null;
        if (!game.TutorialCompleted)
            return game.Inventory.TotalCount > 0
                ? Find(Machine.MachineType.SellOre, "賣礦機")
                : Find(Machine.MachineType.Teleport, "教學礦坑", Machine.LastMineMarker);
        if (!game.HasCompletedLevel(2))
        {
            if (game.HighestLevelReached >= 2 && game.LastMineScene == "Level1" && game.NextUpgradeCost > 0)
            {
                var recipe = fabricator != null ? fabricator.FindRecipe(game.EquipmentLevel + 1) : null;
                if (CanMake(game, recipe))
                    return Find(Machine.MachineType.CraftEquipment, "製造機");
                if (game.Money >= game.NextUpgradeCost)
                    return Find(Machine.MachineType.UpgradeEquipment, "升級機");
                if (game.Inventory.TotalCount > 0)
                    return Find(Machine.MachineType.SellOre, "賣礦機");
            }
            return Find(Machine.MachineType.Teleport, "小礦坑", "Level1");
        }
        if (!game.HasCompletedLevel(3))
            return Find(Machine.MachineType.Teleport, "中礦坑", "Level2");
        if (game.MissingBottle)
        {
            if (game.Money >= game.SupplyPrice(Supply.Oxygen))
                return Find(Machine.MachineType.SellOre, "買氧氣瓶");
            if (game.Inventory.TotalCount > 0) return Find(Machine.MachineType.SellOre, "賣礦籌氧氣費");
            return Find(Machine.MachineType.Teleport, "小礦坑籌氧氣費", "Level1");
        }
        if (game.SealedCount >= GameManager.RequiredValves && game.Debt > 0)
        {
            if (game.Money >= game.Debt) return Find(Machine.MachineType.RepayDebt, "還款機");
            if (game.Inventory.TotalCount > 0) return Find(Machine.MachineType.SellOre, "賣礦機");
            if (game.Money > 0) return Find(Machine.MachineType.RepayDebt, "還款機");
        }
        return Find(Machine.MachineType.Teleport, "大礦坑", "Level3");
    }

    private static string RouteLine(Transform player, Transform target, string name)
    {
        Vector3 offset = target.position - player.position;
        offset.y = 0;
        float distance = offset.magnitude;
        string heading = distance < 1.5f ? "附近" : Bearing(Vector3.SignedAngle(player.forward, offset, Vector3.up));
        return $"{name}　{heading}　{distance:0} m";
    }

    private void DrawLobbyRoute()
    {
        if (!PlaySettings.Guide || SceneManager.GetActiveScene().name != "Lobby") return;
        if (Event.current.type != EventType.Repaint) return;
        var game = GameManager.Instance;
        var station = LobbyTarget(game);
        if (station == null || lobbyPlayer == null || Machine.Nearby == station) return;
        float x = VW - 272, y = VH * .30f;
        Fill(new Rect(x, y, 255, 36), new Color(.03f,.06f,.1f,.9f));
        Fill(new Rect(x, y, 4, 36), new Color(.97f,.73f,.3f));
        GUI.Label(new Rect(x+4, y+6, 250, 26), RouteLine(lobbyPlayer, station.transform, routeLabel), centerStyle);
    }
}