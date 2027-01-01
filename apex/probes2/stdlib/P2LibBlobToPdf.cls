@IsTest
private class P2LibBlobToPdf {
    @IsTest
    static void check() {
        Assert.areEqual('%PDF', EncodingUtil.convertFromHex(EncodingUtil.convertToHex(Blob.toPdf('<p>hi</p>')).left(8)).toString(), '\'%PDF\' ;; EncodingUtil.convertFromHex(EncodingUtil.convertToHex(Blob.toPdf(\'<p>hi</p>\')).left(8)).toString()');
    }
}
