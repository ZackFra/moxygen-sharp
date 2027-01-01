@IsTest
private class ProbeListComparable {
    @IsTest
    static void check() {
        List<Item> items = new List<Item>{new Item(3), new Item(1), new Item(2)};
        items.sort();
        Assert.areEqual(1, items[0].rank, 'areEqual(1, items[0].rank)');
    }

    class Item implements Comparable {
        public Integer rank;
        public Item(Integer r) { rank = r; }
        public Integer compareTo(Object other) { return rank - ((Item) other).rank; }
    }
}
