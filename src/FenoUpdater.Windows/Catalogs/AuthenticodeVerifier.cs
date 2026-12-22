using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography.X509Certificates;
using FenoUpdater.Core.Catalogs;

namespace FenoUpdater.Windows.Catalogs;

/// <summary>
/// Verifies an embedded Authenticode signature with WinVerifyTrust (full chain, revocation checked
/// on the whole chain, no UI) and reports the signer's organisation. Any failure means "not valid";
/// an unreachable revocation server is reported separately so the user is not told it was tampered with.
/// Revocation checks contact the certificate authority's CRL/OCSP servers (SPEC §8).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed partial class AuthenticodeVerifier : ISignatureVerifier
{
    public SignatureCheck Verify(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var path = Path.GetFullPath(filePath);

        // Deny writers for the whole check, so the file we verify is the file we report on.
        using var hold = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var status = WinVerifyTrustStatus(path);
        if (status is CryptERevocationOffline or CertERevocationFailure)
        {
            return SignatureCheck.Offline;
        }

        if (status != 0)
        {
            return SignatureCheck.Invalid;
        }

        try
        {
#pragma warning disable SYSLIB0057 // Only reads the signer certificate; trust was decided by WinVerifyTrust above.
            using var signed = X509Certificate.CreateFromSignedFile(path);
#pragma warning restore SYSLIB0057
            using var signer = X509CertificateLoader.LoadCertificate(signed.GetRawCertData());
            return new SignatureCheck(true, SingleOrganization(signer.SubjectName), signer.Subject);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return SignatureCheck.Invalid;
        }
    }

    /// <summary>The value of the only O= attribute, or null when there is none or more than one.</summary>
    private static string? SingleOrganization(X500DistinguishedName name)
    {
        string? organization = null;
        foreach (var rdn in name.EnumerateRelativeDistinguishedNames())
        {
            if (rdn.HasMultipleElements || rdn.GetSingleElementType().Value != OrganizationOid)
            {
                continue;
            }

            if (organization is not null)
            {
                return null;
            }

            organization = rdn.GetSingleElementValue();
        }

        return organization;
    }

    private const string OrganizationOid = "2.5.4.10";

    private static int WinVerifyTrustStatus(string path)
    {
        var fileInfoPtr = IntPtr.Zero;
        var dataPtr = IntPtr.Zero;
        var pathPtr = Marshal.StringToCoTaskMemUni(path);
        try
        {
            var fileInfo = new WintrustFileInfo
            {
                cbStruct = (uint)Marshal.SizeOf<WintrustFileInfo>(),
                pcwszFilePath = pathPtr,
            };
            fileInfoPtr = Marshal.AllocCoTaskMem(Marshal.SizeOf<WintrustFileInfo>());
            Marshal.StructureToPtr(fileInfo, fileInfoPtr, false);

            var data = new WintrustData
            {
                cbStruct = (uint)Marshal.SizeOf<WintrustData>(),
                dwUIChoice = WtdUiNone,
                fdwRevocationChecks = WtdRevokeWholeChain,
                dwUnionChoice = WtdChoiceFile,
                pFile = fileInfoPtr,
                dwStateAction = WtdStateActionVerify,
                dwProvFlags = WtdRevocationCheckChain | WtdDisableMd2Md4,
            };
            dataPtr = Marshal.AllocCoTaskMem(Marshal.SizeOf<WintrustData>());
            Marshal.StructureToPtr(data, dataPtr, false);

            var action = GenericVerifyV2;
            var result = WinVerifyTrust(InvalidHandle, ref action, dataPtr);

            // Always release the state WinVerifyTrust allocated.
            data = Marshal.PtrToStructure<WintrustData>(dataPtr);
            data.dwStateAction = WtdStateActionClose;
            Marshal.StructureToPtr(data, dataPtr, true);
            _ = WinVerifyTrust(InvalidHandle, ref action, dataPtr);

            return result;
        }
        finally
        {
            if (dataPtr != IntPtr.Zero)
            {
                Marshal.FreeCoTaskMem(dataPtr);
            }

            if (fileInfoPtr != IntPtr.Zero)
            {
                Marshal.FreeCoTaskMem(fileInfoPtr);
            }

            Marshal.FreeCoTaskMem(pathPtr);
        }
    }

    private const int CryptERevocationOffline = unchecked((int)0x80092013);
    private const int CertERevocationFailure = unchecked((int)0x800B010E);
    private static readonly IntPtr InvalidHandle = new(-1);
    private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
    private const uint WtdUiNone = 2;
    private const uint WtdRevokeWholeChain = 1;
    private const uint WtdChoiceFile = 1;
    private const uint WtdStateActionVerify = 1;
    private const uint WtdStateActionClose = 2;
    private const uint WtdRevocationCheckChain = 0x40;
    private const uint WtdDisableMd2Md4 = 0x2000;

    [LibraryImport("wintrust.dll")]
    private static partial int WinVerifyTrust(IntPtr hwnd, ref Guid pgActionID, IntPtr pWVTData);

    [StructLayout(LayoutKind.Sequential)]
    private struct WintrustFileInfo
    {
        public uint cbStruct;
        public IntPtr pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WintrustData
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }
}
