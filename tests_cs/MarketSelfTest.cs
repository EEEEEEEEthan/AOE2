using System.Collections.Generic;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>市场买卖、进贡与陆路贸易车的语义、校验和、快照与确定性自测；返回空列表表示全过。</summary>
public static class MarketSelfTest
{
    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckBuy(failures);
        CheckSell(failures);
        CheckBuySellRejections(failures);
        CheckTradeAmountLimits(failures);
        CheckTribute(failures);
        CheckTributeFee(failures);
        CheckTradeRoute(failures);
        CheckTradeRouteRejections(failures);
        CheckTradeShip(failures);
        CheckTradeShipRejections(failures);
        CheckTradeShipProduction(failures);
        CheckTradeShipDeterministic(failures);
        CheckTradeTechResearch(failures);
        CheckTradeTechEffects(failures);
        CheckCommandDispatch(failures);
        CheckSnapshotExposesRates(failures);
        CheckDeterministic(failures);
        return failures;
    }

    private static long BuildMarket(GameSim sim, int cellX, int cellY, long team)
    {
        sim.AddResource(team, GameSim.ResourceWood, BuildingTypes.Cost(BuildingTypes.Market).Wood);
        long id = sim.IssuePlaceBuilding(BuildingTypes.Market, cellX, cellY, team);
        BuildingSystem.Complete(sim.World, id);
        return id;
    }

    private static void CheckBuy(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 1201, 2, 6);
        BuildMarket(sim, 4, 4, 0);
        sim.AddResource(0, GameSim.ResourceGold, 1000);
        long cost = MarketSystem.BuyCost(sim.World, 0, GameSim.ResourceWood, 100);
        long rateBefore = MarketSystem.Rate(sim.World, 0, GameSim.ResourceWood);
        Expect(failures, MarketSystem.Buy(sim, 0, GameSim.ResourceWood, 100), "buy succeeds with market and gold");
        Expect(failures, sim.Resource(0, GameSim.ResourceGold) == 1000 - cost, "buy deducts gold cost");
        Expect(failures, sim.Resource(0, GameSim.ResourceWood) == 100, "buy delivers resource");
        Expect(failures,
            MarketSystem.Rate(sim.World, 0, GameSim.ResourceWood) > rateBefore,
            "buy raises market rate");
    }

    private static void CheckSell(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 1202, 2, 6);
        BuildMarket(sim, 4, 4, 0);
        sim.AddResource(0, GameSim.ResourceWood, 300);
        long revenue = MarketSystem.SellRevenue(sim.World, 0, GameSim.ResourceWood, 100);
        long rateBefore = MarketSystem.Rate(sim.World, 0, GameSim.ResourceWood);
        long goldBefore = sim.Resource(0, GameSim.ResourceGold);
        Expect(failures, MarketSystem.Sell(sim, 0, GameSim.ResourceWood, 100), "sell succeeds with stock");
        Expect(failures, sim.Resource(0, GameSim.ResourceWood) == 200, "sell removes resource");
        Expect(failures, sim.Resource(0, GameSim.ResourceGold) == goldBefore + revenue, "sell pays gold");
        Expect(failures,
            MarketSystem.Rate(sim.World, 0, GameSim.ResourceWood) < rateBefore,
            "sell lowers market rate");
    }

    private static void CheckBuySellRejections(List<string> failures)
    {
        var withoutMarket = new GameSim(new NavGrid(16, 16), 1203, 2, 6);
        withoutMarket.AddResource(0, GameSim.ResourceGold, 500);
        Expect(failures,
            !MarketSystem.Buy(withoutMarket, 0, GameSim.ResourceWood, 100),
            "buy without a completed market is rejected");
        Expect(failures,
            !MarketSystem.Sell(withoutMarket, 0, GameSim.ResourceWood, 100),
            "sell without a completed market is rejected");

        var sim = new GameSim(new NavGrid(20, 20), 1204, 2, 6);
        BuildMarket(sim, 4, 4, 0);
        long checksum = sim.World.Checksum();
        Expect(failures, !MarketSystem.Buy(sim, 0, GameSim.ResourceWood, 100), "buy without gold is rejected");
        Expect(failures, !MarketSystem.Sell(sim, 0, GameSim.ResourceWood, 100), "sell without stock is rejected");
        Expect(failures, !MarketSystem.Buy(sim, 0, GameSim.ResourceWood, 0), "zero amount buy is rejected");
        Expect(failures, !MarketSystem.Buy(sim, 0, 9, 100), "unknown resource buy is rejected");
        Expect(failures, sim.World.Checksum() == checksum, "rejected trades leave state unchanged");
    }

    private static void CheckTradeAmountLimits(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 1211, 3, 6);
        BuildMarket(sim, 4, 4, 0);
        sim.AddResource(0, GameSim.ResourceGold, 100000);
        sim.AddResource(0, GameSim.ResourceWood, MarketSystem.MaxTradeAmount + 1);
        sim.AddResource(0, GameSim.ResourceFood, MarketSystem.MaxTradeAmount + 1);
        long checksum = sim.World.Checksum();
        long goldBefore = sim.Resource(0, GameSim.ResourceGold);
        long woodBefore = sim.Resource(0, GameSim.ResourceWood);
        long foodBefore = sim.Resource(0, GameSim.ResourceFood);
        long[] oversized = { long.MaxValue, MarketSystem.MaxTradeAmount + 1 };
        foreach (long amount in oversized)
        {
            Expect(failures, !MarketSystem.Buy(sim, 0, GameSim.ResourceWood, amount), "oversized buy is rejected");
            Expect(failures, !MarketSystem.Sell(sim, 0, GameSim.ResourceWood, amount), "oversized sell is rejected");
            Expect(failures, !MarketSystem.Tribute(sim, 0, 1, GameSim.ResourceFood, amount), "oversized tribute is rejected");
        }
        Expect(failures, sim.World.Checksum() == checksum, "oversized trades leave state unchanged");
        Expect(failures, sim.Resource(0, GameSim.ResourceGold) == goldBefore, "oversized trades leave gold unchanged");
        Expect(failures, sim.Resource(0, GameSim.ResourceWood) == woodBefore, "oversized trades leave resource unchanged");
        Expect(failures, sim.Resource(0, GameSim.ResourceFood) == foodBefore, "oversized trades leave tribute stock unchanged");
        Expect(failures, sim.Resource(1, GameSim.ResourceFood) == 0, "oversized tribute does not credit target");
        Expect(failures,
            MarketSystem.Buy(sim, 0, GameSim.ResourceWood, MarketSystem.MaxTradeAmount),
            "buy at the amount cap still succeeds");
    }

    private static void CheckTribute(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 1205, 3, 6);
        sim.AddResource(0, GameSim.ResourceFood, 500);
        Expect(failures, MarketSystem.Tribute(sim, 0, 1, GameSim.ResourceFood, 200), "tribute transfers to target");
        Expect(failures, sim.Resource(0, GameSim.ResourceFood) == 300, "tribute deducts source stock");
        Expect(failures,
            sim.Resource(1, GameSim.ResourceFood) == 140,
            "tribute credits target after default 30% fee");
        long checksum = sim.World.Checksum();
        Expect(failures, !MarketSystem.Tribute(sim, 0, 1, GameSim.ResourceFood, 1000), "over-stock tribute rejected");
        Expect(failures, !MarketSystem.Tribute(sim, 0, 5, GameSim.ResourceFood, 10), "out-of-range target rejected");
        Expect(failures, !MarketSystem.Tribute(sim, 0, 0, GameSim.ResourceFood, 10), "self tribute rejected");
        Expect(failures, sim.World.Checksum() == checksum, "rejected tributes leave state unchanged");
    }

    /// <summary>进贡手续费三档：无科技 30%、铸币 20%、银行 0%，并随研究位图进入校验和。</summary>
    private static void CheckTributeFee(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 1213, 3, 6);
        sim.AddResource(0, GameSim.ResourceGold, 500);
        Expect(failures,
            MarketSystem.TributeFeePercent(sim.World, 0) == MarketSystem.TributeFeeDefault,
            "tribute fee defaults to 30% without research");
        Expect(failures,
            MarketSystem.TributeReceived(sim.World, 0, 100) == 70,
            "default tribute of 100 gold yields 70");
        Expect(failures, MarketSystem.Tribute(sim, 0, 1, GameSim.ResourceGold, 100), "default tribute succeeds");
        Expect(failures, sim.Resource(0, GameSim.ResourceGold) == 400, "sender pays nominal 100 gold");
        Expect(failures, sim.Resource(1, GameSim.ResourceGold) == 70, "target receives 70 gold");

        AoeSim.PlayerProgress progress = sim.Progress(0);
        long checksumBefore = sim.World.Checksum();
        progress.Research |= TechCatalog.ResearchBit(TechCatalog.TechCoinage);
        Expect(failures, sim.World.Checksum() != checksumBefore, "coinage research enters the checksum");
        Expect(failures, MarketSystem.TributeFeePercent(sim.World, 0) == MarketSystem.TributeFeeCoinage,
            "coinage lowers tribute fee to 20%");
        Expect(failures, MarketSystem.Tribute(sim, 0, 1, GameSim.ResourceGold, 100), "coinage tribute succeeds");
        Expect(failures, sim.Resource(1, GameSim.ResourceGold) == 150, "coinage tribute delivers 80 gold");

        progress.Research |= TechCatalog.ResearchBit(TechCatalog.TechBanking);
        Expect(failures, MarketSystem.TributeFeePercent(sim.World, 0) == MarketSystem.TributeFeeBanking,
            "banking removes the tribute fee");
        Expect(failures,
            MarketSystem.TributeReceived(sim.World, 0, 100) == 100,
            "banking tribute delivers the full amount");
        Expect(failures, MarketSystem.Tribute(sim, 0, 1, GameSim.ResourceGold, 100), "banking tribute succeeds");
        Expect(failures, sim.Resource(1, GameSim.ResourceGold) == 250, "banking tribute delivers 100 gold");
    }

    private static void CheckTradeRoute(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 1206, 2, 6);
        long firstMarket = BuildMarket(sim, 2, 2, 0);
        long secondMarket = BuildMarket(sim, 14, 14, 1);
        long cart = sim.SpawnTradeCart(7, 3, 0);
        Expect(failures, sim.IssueTradeRoute(cart, firstMarket, secondMarket), "trade route accepts two markets");
        long goldBefore = sim.Resource(0, GameSim.ResourceGold);
        for (int tick = 0; tick < 600; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.Resource(0, GameSim.ResourceGold) > goldBefore,
            "trade cart earns gold after travelling between markets");
        Expect(failures,
            sim.World.HasComponent(cart, SimComponents.Trade),
            "trade cart keeps its route while running");
    }

    private static void CheckTradeRouteRejections(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 1207, 2, 6);
        long ownMarket = BuildMarket(sim, 2, 2, 0);
        long foreignMarket = BuildMarket(sim, 14, 14, 1);
        long cart = sim.SpawnTradeCart(7, 3, 0);
        Expect(failures,
            !sim.IssueTradeRoute(cart, foreignMarket, ownMarket),
            "trade route rejects a foreign home market");
        Expect(failures, !sim.IssueTradeRoute(cart, ownMarket, ownMarket), "trade route rejects identical markets");
        Expect(failures,
            sim.World.GetValue(cart, SimComponents.Trade, SimComponents.TradeTarget) == -1,
            "rejected route leaves the cart unassigned");
    }

    private static TerrainGrid BandTerrain(int width, int height, int waterFromX, int waterToX)
    {
        TerrainGrid terrain = TerrainGrid.Flat(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = waterFromX; x < waterToX; x++)
            {
                terrain.Set(x, y, TerrainGrid.TypeWater, 0);
            }
        }
        return terrain;
    }

    private static NavGrid BandNav(int width, int height, int waterFromX, int waterToX)
    {
        var nav = new NavGrid(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = waterFromX; x < waterToX; x++)
            {
                nav.SetBlocked(x, y, true);
            }
        }
        return nav;
    }

    private static GameSim NewSeaSim(long seed)
    {
        TerrainGrid terrain = BandTerrain(20, 10, 6, 12);
        NavGrid nav = BandNav(20, 10, 6, 12);
        return new GameSim(nav, seed, 2, 6, null, terrain);
    }

    /// <summary>贸易船在两岸码头之间往返并按距离与价差产金。</summary>
    private static void CheckTradeShip(List<string> failures)
    {
        GameSim sim = NewSeaSim(1240);
        long homeDock = sim.SpawnDock(3, 3, 0);
        long targetDock = sim.SpawnDock(12, 3, 1);
        Expect(failures, homeDock >= 0 && targetDock >= 0, "docks spawned for sea trade");
        long ship = sim.SpawnTradeShip(8, 4, 0);
        Expect(failures, ship >= 0, "trade ship spawned on water");
        Expect(failures,
            Traversal.DomainOf(sim.World, ship) == MovementDomain.Water,
            "trade ship sails in the water domain");
        Expect(failures, sim.IssueTradeRoute(ship, homeDock, targetDock), "sea trade route accepts two docks");
        long goldBefore = sim.Resource(0, GameSim.ResourceGold);
        for (int tick = 0; tick < 1600; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.Resource(0, GameSim.ResourceGold) > goldBefore,
            "trade ship earns gold after travelling between docks");
        Expect(failures,
            sim.World.HasComponent(ship, SimComponents.Trade),
            "trade ship keeps its route while running");
    }

    /// <summary>非法航线：同点、异队起点、陆水互串域一律拒绝且不改状态。</summary>
    private static void CheckTradeShipRejections(List<string> failures)
    {
        GameSim sim = NewSeaSim(1241);
        long homeDock = sim.SpawnDock(3, 3, 0);
        long foreignDock = sim.SpawnDock(12, 3, 1);
        long market = BuildMarket(sim, 2, 6, 0);
        long ship = sim.SpawnTradeShip(8, 4, 0);
        Expect(failures, !sim.IssueTradeRoute(ship, homeDock, homeDock), "sea trade route rejects identical docks");
        Expect(failures, !sim.IssueTradeRoute(ship, foreignDock, homeDock), "sea trade route rejects a foreign home dock");
        Expect(failures, !sim.IssueTradeRoute(ship, market, homeDock), "sea trade route rejects a market terminal");
        Expect(failures,
            sim.World.GetValue(ship, SimComponents.Trade, SimComponents.TradeTarget) == -1,
            "rejected sea route leaves the ship unassigned");

        GameSim landSim = new GameSim(new NavGrid(24, 24), 1242, 2, 6);
        long landMarket = BuildMarket(landSim, 2, 2, 0);
        long otherMarket = BuildMarket(landSim, 14, 14, 1);
        long cart = landSim.SpawnTradeCart(7, 3, 0);
        Expect(failures, landSim.IssueTradeRoute(cart, landMarket, otherMarket),
            "land trade cart still accepts markets");
    }

    /// <summary>码头生产队列可产出贸易船，出生在水面并挂贸易组件。</summary>
    private static void CheckTradeShipProduction(List<string> failures)
    {
        GameSim sim = NewSeaSim(1243);
        sim.AddResource(0, GameSim.ResourceWood, 500);
        sim.AddResource(0, GameSim.ResourceGold, 500);
        sim.AddPopulationCap(0, 10);
        long dock = sim.SpawnDock(3, 3, 0);
        bool accepted = sim.ApplyCommand(new LockstepCommand(
            player: 0,
            kind: LockstepCommand.KindTrain,
            entity: dock,
            aux: UnitDefs.TradeShip));
        Expect(failures, accepted, "dock accepts trade ship train command");
        for (int tick = 0; tick < UnitCatalog.Ticks(UnitDefs.TradeShip); tick++)
        {
            sim.SimulateTick();
        }
        long launched = -1;
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id))
            {
                continue;
            }
            if (sim.World.HasComponent(id, SimComponents.Trade)
                && Traversal.DomainOf(sim.World, id) == MovementDomain.Water)
            {
                launched = id;
            }
        }
        Expect(failures, launched >= 0, "dock launches a trade ship");
        if (launched >= 0)
        {
            int x = (int)Fixed.ToInt(sim.World.GetValue(launched, SimComponents.Position, SimComponents.X));
            int y = (int)Fixed.ToInt(sim.World.GetValue(launched, SimComponents.Position, SimComponents.Y));
            Expect(failures, sim.Terrain.IsWater(x, y), "launched trade ship spawns on water");
        }
    }

    private static void CheckTradeShipDeterministic(List<string> failures)
    {
        Expect(failures, TradeShipRunChecksum() == TradeShipRunChecksum(), "sea trade run is deterministic");
        Expect(failures, TradeShipRunChecksum() != 0, "sea trade checksum is populated");
    }

    private static long TradeShipRunChecksum()
    {
        GameSim sim = NewSeaSim(1244);
        long homeDock = sim.SpawnDock(3, 3, 0);
        long targetDock = sim.SpawnDock(12, 3, 1);
        long ship = sim.SpawnTradeShip(8, 4, 0);
        sim.IssueTradeRoute(ship, homeDock, targetDock);
        for (int tick = 0; tick < 400; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    /// <summary>商队/行会都在市场承载：商队城堡时代可研究，行会需帝王时代。</summary>
    private static void CheckTradeTechResearch(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 1250, 2, 6);
        BuildMarket(sim, 4, 4, 0);
        sim.Progress(0).Age = TechCatalog.AgeCastle;
        sim.AddResource(0, GameSim.ResourceFood, 1000);
        sim.AddResource(0, GameSim.ResourceGold, 1000);
        Expect(failures, sim.Research(0, TechCatalog.TechCaravan),
            "caravan research starts at a castle-age market");
        Expect(failures, !sim.Research(0, TechCatalog.TechGuilds),
            "guilds research is gated behind the imperial age");
        long caravanTicks = TechCatalog.TechResearchTicksFor(TechCatalog.TechCaravan);
        for (long tick = 0; tick < caravanTicks; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, sim.IsResearched(0, TechCatalog.TechCaravan),
            "caravan research completes");
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        Expect(failures, sim.Research(0, TechCatalog.TechGuilds),
            "guilds research starts at an imperial-age market");
    }

    /// <summary>商队缩短单程耗时，行会提高同距离到站黄金；含科技运行校验和稳定。</summary>
    private static void CheckTradeTechEffects(List<string> failures)
    {
        long baseGold = FirstTripGold(研究位图.空, out int baseTicks);
        long guildGold = FirstTripGold(TechCatalog.ResearchBit(TechCatalog.TechGuilds), out _);
        long caravanGold = FirstTripGold(TechCatalog.ResearchBit(TechCatalog.TechCaravan), out int caravanTicks);
        Expect(failures, baseGold > 0 && baseTicks > 0, "baseline trade trip lands and pays gold");
        Expect(failures, guildGold > baseGold, "guilds raises the gold paid for the same trip");
        Expect(failures, caravanTicks < baseTicks,
            "caravan shortens the time to the first trade arrival");
        Expect(failures, caravanGold > 0, "caravan trade still pays gold");
        Expect(failures, TradeTechChecksum() == TradeTechChecksum(),
            "trade tech run is deterministic");
        Expect(failures, TradeTechChecksum() != 0, "trade tech checksum is populated");
    }

    private static long FirstTripGold(研究位图 research, out int ticks)
    {
        var sim = new GameSim(new NavGrid(24, 24), 1251, 2, 6);
        long firstMarket = BuildMarket(sim, 2, 2, 0);
        long secondMarket = BuildMarket(sim, 14, 14, 1);
        sim.Progress(0).Research = research;
        long cart = sim.SpawnTradeCart(7, 3, 0);
        sim.IssueTradeRoute(cart, firstMarket, secondMarket);
        long goldBefore = sim.Resource(0, GameSim.ResourceGold);
        for (int tick = 0; tick < 3000; tick++)
        {
            sim.SimulateTick();
            long gold = sim.Resource(0, GameSim.ResourceGold);
            if (gold > goldBefore)
            {
                ticks = tick + 1;
                return gold - goldBefore;
            }
        }
        ticks = -1;
        return 0;
    }

    private static long TradeTechChecksum()
    {
        var sim = new GameSim(new NavGrid(24, 24), 1252, 2, 6);
        long firstMarket = BuildMarket(sim, 2, 2, 0);
        long secondMarket = BuildMarket(sim, 14, 14, 1);
        sim.Progress(0).Research = 研究位图.空
            .置位(TechCatalog.TechCaravan)
            .置位(TechCatalog.TechGuilds);
        long cart = sim.SpawnTradeCart(7, 3, 0);
        sim.IssueTradeRoute(cart, firstMarket, secondMarket);
        for (int tick = 0; tick < 600; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static void CheckCommandDispatch(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 1208, 2, 6);
        BuildMarket(sim, 4, 4, 0);
        sim.AddResource(0, GameSim.ResourceGold, 500);
        var buy = new LockstepCommand(
            player: 0, kind: LockstepCommand.KindMarketBuy, cellX: 100, aux: GameSim.ResourceWood);
        Expect(failures, sim.ApplyCommand(buy), "market buy command is accepted");
        Expect(failures, sim.Resource(0, GameSim.ResourceWood) == 100, "market buy command moves resources");
        long checksum = sim.World.Checksum();
        var outOfRange = new LockstepCommand(
            player: 7, kind: LockstepCommand.KindMarketBuy, cellX: 100, aux: GameSim.ResourceWood);
        Expect(failures, !sim.ApplyCommand(outOfRange), "market buy command from unknown player is rejected");
        Expect(failures, sim.World.Checksum() == checksum, "rejected market command leaves state unchanged");
    }

    private static void CheckSnapshotExposesRates(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 1209, 2, 6, MatchConfig.Standard);
        BuildMarket(sim, 4, 4, 0);
        sim.AddResource(0, GameSim.ResourceGold, 500);
        MarketSystem.Buy(sim, 0, GameSim.ResourceWood, 100);
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        Expect(failures,
            frame.Players[0].MarketWood == MarketSystem.Rate(sim.World, 0, GameSim.ResourceWood),
            "snapshot exposes traded market rate");
        Expect(failures,
            frame.Players[1].MarketWood == MarketSystem.BaseRate,
            "snapshot defaults untouched market rate");
        Expect(failures,
            decoded.Players[0].MarketWood == frame.Players[0].MarketWood
            && decoded.Players[1].MarketWood == frame.Players[1].MarketWood,
            "snapshot roundtrip keeps market rates");
    }

    private static void CheckDeterministic(List<string> failures)
    {
        Expect(failures, MarketRunChecksum() == MarketRunChecksum(), "market run is deterministic");
        Expect(failures, MarketRunChecksum() != 0, "market checksum is populated");
    }

    private static long MarketRunChecksum()
    {
        var sim = new GameSim(new NavGrid(24, 24), 1210, 2, 6);
        long firstMarket = BuildMarket(sim, 2, 2, 0);
        long secondMarket = BuildMarket(sim, 14, 14, 1);
        sim.AddResource(0, GameSim.ResourceGold, 2000);
        sim.AddResource(0, GameSim.ResourceWood, 500);
        MarketSystem.Buy(sim, 0, GameSim.ResourceWood, 300);
        MarketSystem.Sell(sim, 0, GameSim.ResourceWood, 100);
        MarketSystem.Tribute(sim, 0, 1, GameSim.ResourceGold, 50);
        long cart = sim.SpawnTradeCart(7, 3, 0);
        sim.IssueTradeRoute(cart, firstMarket, secondMarket);
        for (int tick = 0; tick < 300; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }
}
