using System;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace OcularOrifice {
static class Program {
 [STAThread] static void Main(string[] args){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  string root=AppDomain.CurrentDomain.BaseDirectory;
  string incoming=Core.ExtractIncomingUrl(args);
  bool firstRun=Array.Exists(args??new string[0],a=>String.Equals(a,"--first-run",StringComparison.OrdinalIgnoreCase));
  string key=Core.InstanceKey(root),pipe=Core.PipeName(root);
  using(var mutex=new Mutex(false,"Local\\OcularOrifice-"+key)){
   bool acquired=false;
   try{
    try{acquired=mutex.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}
    if(!acquired){
     if(!String.IsNullOrWhiteSpace(incoming)&&Core.SendToExisting(pipe,incoming,900))return;
     MessageBox.Show("Ocular Orifice je već pokrenut iz ovog foldera.");return;
    }
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm(incoming,pipe,firstRun));
   }finally{if(acquired)mutex.ReleaseMutex();}
  }
 }
}
}
