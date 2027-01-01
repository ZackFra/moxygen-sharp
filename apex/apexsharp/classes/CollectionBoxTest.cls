@IsTest
private class CollectionBoxTest {
    @IsTest
    static void copiesLists() {
        List<String> source = new List<String>{ 'a', 'b' };
        List<String> copy = CollectionBox.copy(source);
        copy.add('c');
        Assert.areEqual(2, source.size(), 'source unchanged');
        Assert.areEqual(3, copy.size(), 'copy grew');
    }

    @IsTest
    static void reportsSize() {
        Assert.areEqual(0, CollectionBox.size(new List<String>()), 'empty');
        Assert.areEqual(2, CollectionBox.size(new List<String>{ 'a', 'b' }), 'two');
    }

    @IsTest
    static void readsEnds() {
        List<String> values = new List<String>{ 'a', 'b', 'c' };
        Assert.areEqual('a', CollectionBox.first(values), 'first');
        Assert.areEqual('c', CollectionBox.last(values), 'last');
        Assert.areEqual(null, CollectionBox.first(new List<String>()), 'empty first');
    }

    @IsTest
    static void sortsLists() {
        List<String> sorted = CollectionBox.sorted(new List<String>{ 'c', 'a', 'b' });
        Assert.areEqual('a', sorted[0], 'sorted first');
        Assert.areEqual('c', sorted[2], 'sorted last');
    }

    @IsTest
    static void uniquesValues() {
        Set<String> values = CollectionBox.unique(new List<String>{ 'a', 'a', 'b' });
        Assert.areEqual(2, values.size(), 'unique size');
        Assert.isTrue(values.contains('b'), 'contains b');
    }

    @IsTest
    static void countsValues() {
        Map<String, Integer> counts = CollectionBox.counts(new List<String>{ 'a', 'b', 'a' });
        Assert.areEqual(2, CollectionBox.lookup(counts, 'a'), 'a count');
        Assert.areEqual(1, CollectionBox.lookup(counts, 'b'), 'b count');
    }

    @IsTest
    static void listsSortedKeys() {
        Map<String, Integer> counts = CollectionBox.counts(new List<String>{ 'b', 'a' });
        List<String> keys = CollectionBox.keys(counts);
        Assert.areEqual('a', keys[0], 'first key');
        Assert.areEqual('b', keys[1], 'second key');
    }

    @IsTest
    static void detectsMissingKeys() {
        Map<String, Integer> counts = CollectionBox.counts(new List<String>{ 'a' });
        Assert.isTrue(CollectionBox.hasKey(counts, 'a'), 'has a');
        Assert.isFalse(CollectionBox.hasKey(counts, 'z'), 'missing z');
        Assert.areEqual(null, CollectionBox.lookup(counts, 'z'), 'missing lookup');
    }

    @IsTest
    static void buildsRanges() {
        List<Integer> values = CollectionBox.range(2, 5);
        Assert.areEqual(3, values.size(), 'range size');
        Assert.areEqual(2, values[0], 'range start');
        Assert.areEqual(4, values[2], 'range end');
    }

    @IsTest
    static void reversesLists() {
        List<String> values = CollectionBox.reverse(new List<String>{ 'a', 'b', 'c' });
        Assert.areEqual('c', values[0], 'reversed first');
        Assert.areEqual('a', values[2], 'reversed last');
    }

    @IsTest
    static void updatesIndexedItems() {
        List<String> values = new List<String>{ 'a', 'b' };
        values.set(1, 'z');
        Assert.areEqual('z', values[1], 'set index');
        Assert.areNotEqual('b', values[1], 'old value gone');
    }

    @IsTest
    static void removesItems() {
        List<String> values = new List<String>{ 'a', 'b', 'c' };
        values.remove(1);
        Assert.areEqual(2, values.size(), 'removed');
        Assert.areEqual('c', values[1], 'shifted');
    }

    @IsTest
    static void clearsMaps() {
        Map<String, Integer> counts = CollectionBox.counts(new List<String>{ 'a' });
        counts.clear();
        Assert.isTrue(counts.isEmpty(), 'cleared');
    }

    @IsTest
    static void iteratesSets() {
        Set<String> values = CollectionBox.unique(new List<String>{ 'x', 'y' });
        Integer seen = 0;
        for (String value : values) {
            seen++;
            Assert.isTrue(value == 'x' || value == 'y', 'member');
        }
        Assert.areEqual(2, seen, 'visited');
    }
}
