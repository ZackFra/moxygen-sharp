namespace Apex.System;

public static partial class RecipesCompat
{
    // FileType values the platform assigns to file extensions.
    private static readonly Dictionary<string, string> KnownFileTypes = FileTypes();

    private static Dictionary<string, string> FileTypes()
    {
        static string[] Words(string s) => s.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        var map = new Dictionary<string, string>();
        foreach (var e in Words("""
aac ai amr asf avi avif bmp c caf cpp css csv dwg eps exe gif gzip htm html ics ini insight jar java jfif jpeg jpg js json log m4a m4v mhtm mhtml mov
mp3 mp4 mpeg mpg msg odp ods odt ogg ogv pdf pjpeg png pps ppsx psd rtf shtm shtml snote sql svg tif tiff usdz vcf vtt wav webp wma wmv xhtml xml yaml
zip
""")) map[e] = e.ToUpperInvariant();
        foreach (var e in Words("""
123 3dm 3ds 3ga 3gpp 3mf 7z 8svx aa aab aax abc abw ac3 accdb accde accdr accdt ace act ada adb ade adoc adp ads afdesign afphoto aif aiff all amf ape
apex apk app appx arj arrow arw asc asciidoc ascx ashx asm asmx asp aspx ass asx atom au avro awb awk axd azw azw3 b64 bak bas bash bat bib bik bin
blend boxnote bw bz bz2 c4d cab canvas cap catdrawing catpart catproduct cbl cbr cbz cc cda cdr cdx cer cfc cfg cfm cfml chm cjs ckpt cl class clj
cljc cljs cls cmake cmd cmp cob coffee component conf config core cpl cr2 cr3 crt cs csh cshtml csproj csr ctl cts cue cur cxx dae dart dat db db3 dbf
dct ddl dds deb dem der design dff dfm dfxp dgn dif divx diz djv djvu dll dmg dml dmp dng dotm dpr drv drw dsf dta dtd dts dtx dump dvf dvi dvr-ms dwf
dwfx dws dwt dxf e57 eac3 ear ec2 ecw edn ejs el elm emlx env epub erb erf erl err etl evt evtx ex exr exs f f4a f4p f4v f77 f90 f95 fb2 fbx feather
fig fish fit fla flac flatpak flv fnc for fpt frm fs fsi fsx gcode gdb gdoc gdraw gemspec geojson gform gguf glb gltf go googledoc googlesheet
googleslide gpg gpx gradle groovy gsheet gslide gslides gsm gz h h5 handlebars har hbs hdf hdf5 hdmp hdr heic heics heif hh hlp hpp hqx hrl hs hwp
hwpx hxx iam ica ical icns ico idw ifb ifc ifczip iges igs iklax img iml inc indd indt inf ins ipa ipn ipt ipynb iso ivf ivs j2k jade jks jl jp2 jpf
jpm jpx jsf json5 jsonl jsp jspx jsx jt kar kdb kdbx kdc keras key keynote keystore kml kmz ksh kt kts las latex laz ldf ldif less lhs link liquid
lisp lit lnk lrc lsp ltx lua lwo lwp lws lz lz4 lzma m m1v m2p m2ts m2v m3u m3u8 m4b m4p m4r ma make man map markdown master mat max mb mbox mcontent
mda mdb mde mdf mdmp mdown mdx mid midi mif mj2 mjs mk mkd mkdn mkv ml mli mm mmf mobi mobileconfig mobileprovision mod mogg mp2 mpc mpe mpga mpp mpt
mpv mpw mpx mrw msi msix msp mst msu msv mts mustache mysql nasm nc nc4 ndf ndjson ndx nef nfo ninja nmf nrg nrw nsv numbers nuspec obj ocx odc odf
odg odi odm oft oga ogm ogx one onea onenote onepkg onetoc2 onnx opml opus orc orf org osm ost otg oth otp ots ott out ova ovf ovpn oxps p12 p7b p7c
p7m p7s p8 page pages parquet pas pb pbm pbtxt pcap pcapng pcx pef pem perl pfx pgm pgp pgsql php php3 php4 php5 phtml pkb pkg pks pl plb plist
pls plsql ply pm pnm pod pom por potm pp ppam ppk ppm ppsm prc prj prn properties props provisionprofile prt ps ps1 psd1 psm1 pst psv pt pth pts pub
pug pxd py pyc pyd pyo pyw pyx qcow2 qcp qpw quip quipchat quipslide quiptemplate r ra raf rake ram rar raw razor rb rdata rdp rds rec reg resx rfa
rft rkt rm rmd rmi rmvb roq rpm rs rss rst rte rv rvt rw2 s s3db sab safetensors sam sar sas7bdat sass sat sav sbv sc scala scm scr scss sda sdc sdd
sdw sea sed sfdc sgl sh shn shp shx sid sig sit sitx sketch skp sl3 slack slackcanvas slackdata slacklist sldasm slddrw sldm sldprt sldx slide slk sln
smf smi smil sml snap snd sps spx sqlite sqlite3 srf srt srw ss ssa ssh ssi stc std step sti stl stm storyboard stp stw sty styl sub sv svelte
swift sxc sxd sxg sxi sxm sxw sylk sys t tab tar targets tbz tbz2 tcl tcx template tex texi tflite tga tgz thmx tk tmp tod toml topojson torrent trace
trg trigger trn ts tsql tsv tsx tta ttml tts twig txz url usd usda usdc uue v vb vbe vbhtml vbproj vbs vcard vcs vcxproj vdx vhd vhdl vhdx vmdk vnc
vob voc vor vox vrml vsdm vsdx vss vssm vssx vst vstm vstx vsw vsx vtx vue vw war wasm wat wave wax wb1 wb2 wb3 wbmp weba webloc webm wk1 wk3 wk4 wks
wm wmp wp wp5 wp6 wpd wps wpt wri wrl wsdl wtv wv wvx x3d x3f x_b x_t xaml xap xbm xib xla xlam xlr xlsb xltm xlw xpm xps xpt xsd xsl xslt xspf xvid
xz yml yuv z zabw zipx zsh zst zzz
""")) map[e] = "UNKNOWN";
        foreach (var p in Words("""
3g2=V3G2 3gp=V3GP doc=WORD docm=WORD_M dot=WORDT dotx=WORD_T md=MARKDOWN mht=RFC822 pot=POWER_POINTT potx=POWER_POINT_T ppt=POWER_POINT
pptm=POWER_POINT_M pptx=POWER_POINT_X swf=FLASH txt=TEXT vsd=VISIO xls=EXCEL xlsm=EXCEL_M xlt=EXCELT xltx=EXCEL_T
""")) map[p.Split('=')[0]] = p.Split('=')[1];
        return map;
    }
}
