@IsTest
private class P2LibZipLevel {
    @IsTest
    static void check() {
        Compression.ZipWriter w = new Compression.ZipWriter();
        w.setLevel(Compression.Level.BEST_COMPRESSION);
        w.setMethod(Compression.Method.DEFLATED);
        w.addEntry('a.txt', Blob.valueOf('abc'.repeat(100)));
        Compression.ZipReader r = new Compression.ZipReader(w.getArchive());
        Assert.areEqual(300, r.extract('a.txt').size(), '300 ;; r.extract(\'a.txt\').size()');
        Assert.isTrue(r.getEntry('a.txt').getCompressedSize() < 300, 'r.getEntry(\'a.txt\').getCompressedSize() < 300');
    }
}
