@IsTest
private class P2LibZipMap {
    @IsTest
    static void check() {
        Compression.ZipWriter w = new Compression.ZipWriter();
        w.addEntry('a.txt', Blob.valueOf('hello'));
        w.addEntry('dir/b.txt', Blob.valueOf('world!'));
        Compression.ZipReader r = new Compression.ZipReader(w.getArchive());
        Assert.isTrue(r.getEntriesMap().containsKey('a.txt'), 'r.getEntriesMap().containsKey(\'a.txt\')');
        Assert.isTrue(r.getEntryNames().contains('dir/b.txt'), 'r.getEntryNames().contains(\'dir/b.txt\')');
    }
}
