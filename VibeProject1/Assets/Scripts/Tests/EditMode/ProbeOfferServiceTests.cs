using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>제시 목록·넘겨주기(설계 177 §5).</summary>
    public class ProbeOfferServiceTests
    {
        private sealed class Spender : IGoldSpender
        {
            public int OwnedGold { get; set; } = 100;
            public event System.Action Changed { add { } remove { } }
            public bool CanAfford(int amount) => amount <= OwnedGold;
            public IReadOnlyList<string> PreviewWithdrawal(int amount) => new List<string>();
            public bool TrySpend(int amount)
            {
                if (!CanAfford(amount)) return false;
                OwnedGold -= amount;
                return true;
            }
            public void Refund(int amount) => OwnedGold += amount;
        }

        private static readonly GoldTestItem Ring = new("ring", 1, 1);
        private static readonly GoldTestItem Letter = new("letter", 1, 1);
        private static readonly GoldTestItem Wheat = new("wheat", 1, 1);
        private static readonly GoldTestItem GoldBox = new("gold-box", 1, 1);

        private GoldTestInventory personal;
        private GoldTestInventory cargo;
        private Spender gold;
        private ProbeOfferService service;

        [SetUp]
        public void SetUp()
        {
            personal = Inventory();
            cargo = Inventory();
            gold = new Spender();
            personal.Place(Ring, 0, 0, "A");
            personal.Place(Ring, 1, 0, "A");
            personal.Place(Letter, 2, 0, "A");
            cargo.Place(Wheat, 0, 0, "A");
            cargo.Stage(Wheat);
            cargo.Place(GoldBox, 1, 0, "A");
            var sources = new ProbeOfferSources
            {
                Cargo = cargo, CargoSettlement = new CargoTestSettlement(cargo), Gold = gold,
                IsGoldItem = id => id == "gold-box", PriceOf = id => id == "letter" ? 0 : 10,
            };
            sources.Personal.Add((personal, personal));
            service = new ProbeOfferService(sources);
        }

        private static GoldTestInventory Inventory()
        {
            var inventory = new GoldTestInventory(GoldTestInventory.Section("A", 4, 1));
            foreach (var item in new[] { Ring, Letter, Wheat, GoldBox }) inventory.AddDefinition(item);
            return inventory;
        }

        [Test]
        public void List_GroupsById_WithoutGoldBoxes()
        {
            CollectionAssert.AreEqual(new[] { "ring:2", "letter:1", "wheat:2" }, service.ListItems(false).Select(i => $"{i.ItemId}:{i.Count}"));
            CollectionAssert.AreEqual(new[] { "ring", "wheat" }, service.ListItems(true).Select(i => i.ItemId), "금전 제시는 가격 있는 것만");
        }

        [Test]
        public void HandOver_Money_SpendsOrRefuses()
        {
            Assert.IsTrue(service.TryHandOver(ProbeOffer.Money(30)));
            Assert.AreEqual(70, gold.OwnedGold);
            Assert.IsFalse(service.TryHandOver(ProbeOffer.Money(71)));
            Assert.AreEqual(70, gold.OwnedGold);
        }

        [Test]
        public void HandOver_Item_RemovesExactlyOne()
        {
            Assert.IsTrue(service.TryHandOver(ProbeOffer.Item("ring")));
            Assert.AreEqual(2, personal.Items.Count);
            Assert.IsTrue(service.TryHandOver(ProbeOffer.Item("wheat")));
            Assert.AreEqual(1, cargo.Items.Count(i => i.Definition.Id == "wheat") + cargo.StagedItems.Count);
        }

        [Test]
        public void HandOver_MissingItem_Fails()
        {
            Assert.IsFalse(service.TryHandOver(ProbeOffer.Item("ghost")));
        }
    }
}
