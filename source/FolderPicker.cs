using System;
using System.IO;
using System.Runtime.InteropServices;

namespace OcularOrifice {
// Native Common Item Dialog: address bar, search, Quick Access and folder selection.
static class FolderPicker {
 public static string Choose(IntPtr owner,string initial) { return Choose(owner,initial,"en"); }
 public static string Choose(IntPtr owner,string initial,string language) {
  var dialog=(IFileDialog)new FileOpenDialog(); IShellItem start=null,result=null;
  try {
   dialog.SetOptions(0x20|0x40|0x800|0x2000000|0x8); // PICKFOLDERS | FORCEFILESYSTEM | PATHMUSTEXIST | DONTADDTORECENT
   dialog.SetTitle(L.T("FolderPickerTitle",language));dialog.SetOkButtonLabel(L.T("FolderPickerOk",language));
   if(Directory.Exists(initial)){Guid iid=typeof(IShellItem).GUID;if(SHCreateItemFromParsingName(Path.GetFullPath(initial),IntPtr.Zero,ref iid,out start)==0)dialog.SetFolder(start);}
   int hr=dialog.Show(owner);if(hr==unchecked((int)0x800704C7))return null;Marshal.ThrowExceptionForHR(hr);
   dialog.GetResult(out result);IntPtr path;result.GetDisplayName(0x80058000,out path);try{return Marshal.PtrToStringUni(path);}finally{Marshal.FreeCoTaskMem(path);}
  }finally{if(result!=null)Marshal.ReleaseComObject(result);if(start!=null)Marshal.ReleaseComObject(start);Marshal.ReleaseComObject(dialog);}
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,out IShellItem item);
 [ComImport,Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")] class FileOpenDialog {}
 [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IShellItem {
  void BindToHandler(IntPtr pbc,ref Guid bhid,ref Guid riid,out IntPtr ppv);
  void GetParent(out IShellItem parent);
  void GetDisplayName(uint sigdn,out IntPtr name);
  void GetAttributes(uint mask,out uint attributes);
  void Compare(IShellItem other,uint hint,out int order);
 }
 [ComImport,Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFileDialog {
  [PreserveSig] int Show(IntPtr owner);
  void SetFileTypes(uint count,IntPtr specs);void SetFileTypeIndex(uint index);void GetFileTypeIndex(out uint index);
  void Advise(IntPtr events,out uint cookie);void Unadvise(uint cookie);
  void SetOptions(uint options);void GetOptions(out uint options);
  void SetDefaultFolder(IShellItem item);void SetFolder(IShellItem item);void GetFolder(out IShellItem item);void GetCurrentSelection(out IShellItem item);
  void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);void GetFileName(out IntPtr name);
  void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
  void GetResult(out IShellItem item);void AddPlace(IShellItem item,uint alignment);void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string extension);
  void Close(int hr);void SetClientGuid(ref Guid guid);void ClearClientData();void SetFilter(IntPtr filter);
 }
}
}

