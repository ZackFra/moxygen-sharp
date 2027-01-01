@IsTest
private class P2LibZipEntry {
    @IsTest
    static void check() {
        Compression.ZipWriter w = new Compression.ZipWriter();
        w.addEntry('a.txt', Blob.valueOf('hello'));
        w.addEntry('dir/b.txt', Blob.valueOf('world!'));
        Compression.ZipReader r = new Compression.ZipReader(w.getArchive());
        Compression.ZipEntry e = r.getEntry('dir/b.txt');
        Assert.areEqual('dir/b.txt', e.getName(), '\'dir/b.txt\' ;; e.getName()');
        Assert.areEqual(6, e.getUncompressedSize(), '6 ;; e.getUncompressedSize()');
        Assert.areEqual('world!', r.extract(e).toString(), '\'world!\' ;; r.extract(e).toString()');
    }
}
