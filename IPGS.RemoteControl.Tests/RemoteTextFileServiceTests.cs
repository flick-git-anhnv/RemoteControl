using System.Text;
using IPGS.RemoteControl.CcuClient;
using Xunit;

namespace IPGS.RemoteControl.Tests;

/// <summary>Đọc / sửa file văn bản trên máy đích: mã hoá, kiểu xuống dòng, chặn file nhị phân, lệnh sudo.</summary>
[Trait("Cluster", "C05-FileTransfer")]
public class RemoteTextFileServiceTests
{
    private static RemoteTextDocumentParts Decode(byte[] bytes, string defaultEol = "\n")
    {
        Assert.True(RemoteTextCodec.TryDecode(bytes, defaultEol, out var parts, out string error), error);
        return parts;
    }

    [Fact]
    public void Utf8Lf_RoundTrip_IsByteIdentical()
    {
        byte[] original = Encoding.UTF8.GetBytes("a=1\nTên=Trạm cổng\n");
        var parts = Decode(original);
        Assert.Equal(RemoteTextEncoding.Utf8, parts.Encoding);
        Assert.Equal("\n", parts.LineEnding);
        Assert.Equal(original, RemoteTextCodec.Encode(parts.Text, parts.Encoding, parts.LineEnding));
    }

    [Fact]
    public void Utf8BomCrlf_IsKept_AndTextNormalizedForEditing()
    {
        byte[] original = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("[Agent]\r\nPort=17600\r\n")];
        var parts = Decode(original);
        Assert.Equal(RemoteTextEncoding.Utf8Bom, parts.Encoding);
        Assert.Equal("\r\n", parts.LineEnding);
        Assert.Equal("[Agent]\nPort=17600\n", parts.Text);
        Assert.Equal(original, RemoteTextCodec.Encode(parts.Text, parts.Encoding, parts.LineEnding));
    }

    [Fact]
    public void Encode_TextFromEditorWithMixedNewlines_UsesFileLineEnding()
    {
        // Dán đoạn có \r\n vào file LF → lưu ra toàn LF; file CRLF → toàn CRLF.
        Assert.Equal("a\nb\nc", Encoding.UTF8.GetString(RemoteTextCodec.Encode("a\r\nb\nc", RemoteTextEncoding.Utf8, "\n")));
        Assert.Equal("a\r\nb\r\nc", Encoding.UTF8.GetString(RemoteTextCodec.Encode("a\r\nb\nc", RemoteTextEncoding.Utf8, "\r\n")));
    }

    [Fact]
    public void Utf16LeBom_RoundTrip()
    {
        byte[] original = [0xFF, 0xFE, .. Encoding.Unicode.GetBytes("Windows Registry Editor\r\n")];
        var parts = Decode(original);
        Assert.Equal(RemoteTextEncoding.Utf16LeBom, parts.Encoding);
        Assert.Equal(original, RemoteTextCodec.Encode(parts.Text, parts.Encoding, parts.LineEnding));
    }

    [Fact]
    public void Utf16BeBom_RoundTrip()
    {
        byte[] original = [0xFE, 0xFF, .. Encoding.BigEndianUnicode.GetBytes("x\n")];
        var parts = Decode(original);
        Assert.Equal(RemoteTextEncoding.Utf16BeBom, parts.Encoding);
        Assert.Equal(original, RemoteTextCodec.Encode(parts.Text, parts.Encoding, parts.LineEnding));
    }

    [Theory]
    [InlineData(new byte[] { 0x7F, 0x45, 0x4C, 0x46, 0x02, 0x01, 0x00, 0x00 })]   // ELF
    [InlineData(new byte[] { 0x61, 0x00, 0x62 })]                                  // có byte 0
    [InlineData(new byte[] { 0x43, 0x61, 0xE9, 0x0A })]                            // Latin-1 'é' — không phải UTF-8
    public void BinaryOrNonUtf8_IsRejected(byte[] bytes)
    {
        Assert.False(RemoteTextCodec.TryDecode(bytes, "\n", out _, out string error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void EmptyFile_UsesDefaultLineEnding()
    {
        var parts = Decode([], "\r\n");
        Assert.Equal("", parts.Text);
        Assert.Equal("\r\n", parts.LineEnding);
    }

    [Theory]
    [InlineData("a\r\nb\r\nc\n", "\r\n")]   // đa số CRLF
    [InlineData("a\nb\nc\r\n", "\n")]
    [InlineData("không xuống dòng", "\n")]
    public void DetectLineEnding_PicksMajority(string raw, string expected)
    {
        Assert.Equal(expected, RemoteTextCodec.DetectLineEnding(raw, "\n"));
    }

    [Fact]
    public void BuildSudoCommand_PassesPathsAsQuotedArguments_NotInsideScript()
    {
        string cmd = RemoteTextFileService.BuildSudoCommand(RemoteTextFileService.BuildSudoWriteScript(),
            "/home/kztek/.ipgs-edit-1.tmp", "/etc/it's my;file $(x).conf");

        Assert.StartsWith("sudo -S -p '' sh -c ", cmd);
        Assert.EndsWith(" sh '/home/kztek/.ipgs-edit-1.tmp' '/etc/it'\\''s my;file $(x).conf'", cmd);
        Assert.DoesNotContain("password", cmd, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SudoScripts_UseDollarArgs_AndSizeLimit()
    {
        Assert.Contains("\"$1\"", RemoteTextFileService.BuildSudoReadScript());
        Assert.Contains(RemoteTextCodec.MaxEditableBytes.ToString(), RemoteTextFileService.BuildSudoReadScript());
        Assert.Equal("cat -- \"$1\" > \"$2\"", RemoteTextFileService.BuildSudoWriteScript());
    }

    [Fact]
    public void SudoReadOutput_ParsesMetaAndBase64_IgnoringLinesBefore()
    {
        byte[] content = Encoding.UTF8.GetBytes("root:x:0:0\n");
        string b64 = Convert.ToBase64String(content);
        string output = $"noise\nMETA {content.Length} 1732950000\n{b64[..8]}\n{b64[8..]}\n";

        var (size, mtime) = RemoteTextFileService.ParseMeta(output);
        Assert.Equal(content.Length, size);
        Assert.Equal(1732950000, mtime);
        Assert.Equal(content, RemoteTextFileService.DecodeSudoReadOutput(output));
    }

    [Fact]
    public void ParseMeta_Missing_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => RemoteTextFileService.ParseMeta("sudo: something\n"));
    }
}
