@IsTest
private class P2LibZip {
    @IsTest
    static void check() {
        Compression.ZipWriter w = new Compression.ZipWriter();
        w.addEntry('a.txt', Blob.valueOf('hello'));
        w.addEntry('dir/b.txt', Blob.valueOf('world!'));
        Compression.ZipReader r = new Compression.ZipReader(w.getArchive());
        Assert.areEqual(2, r.getEntries().size(), '2 ;; r.getEntries().size()');
        Assert.areEqual('hello', r.extract('a.txt').toString(), '\'hello\' ;; r.extract(\'a.txt\').toString()');
    }
}
