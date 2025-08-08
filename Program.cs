using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using HDT.Executors;
using HDT.Factories;
using HDT.Models;
using HDT.Services;
using HDT.ViewModels;
using Microsoft.VisualBasic;
using HDT.TCL_MESH;
using System.CodeDom.Compiler;

namespace HDT
{
    public class Program
    {
        public enum TEST_STATUS
        {
            TEST_READY,
            TEST_WAITDUT,
            TEST_RUNNING,
            TEST_FINISH
        }

        private int index = 0;

        public int Index
        {
            get { return index; }
            set { index = value; }
        }

        ITestExecutor executor { get; set; }
        public string DownloadFilePath { get; private set; }
        public string DevicePort { get; private set; }
        public string ST_LINK_TOOL { get; private set; }
        private System.Timers.Timer downloadTimer { get; set; } = new System.Timers.Timer(1000);

        private string portName { get; set; }

        bool finalResult = false;
        public string PortName
        {
            get { return portName; }
            set { portName = value; }
        }

        public System.Timers.Timer DownloadTimer
        {
            get { return downloadTimer; }
            set { downloadTimer = value; }
        }

        private TEST_STATUS eST_STATUS { get; set; }
        public TEST_STATUS EST_STATUS
        {
            get { return eST_STATUS; }
            set
            {
                eST_STATUS = value;
                updateTestStatus(value);
            }
        }

        downControlViewModel myView { get; set; }

        public SequenceInfo sequence { get; set; }

        public Program(downControlViewModel _mainView)
        {
            myView = _mainView;
        }

        public void run(string _ScanInput = "")
        {
            try
            {
                EST_STATUS = TEST_STATUS.TEST_RUNNING;
                executor.MainView.Time = " 0 S";
                executor.MainView.TestLog = "";

                executor.MainView.ScanContent = _ScanInput;
                executor.MainView.TestLog += "Scan input content: " + executor.MainView.ScanContent;
                executor.MainView.TestLog += "\r\n";


                executor.MainView.TestLog += "********** Test Start **********\r\n";
                DownloadTimer.Start();
                //DisplaySequenceInfo(sequence);
                finalResult = ExecuteTestSequence(executor, sequence.TestItems);
                EST_STATUS = TEST_STATUS.TEST_FINISH;
                DownloadTimer.Stop();
            }
            catch (Exception ex)
            {
                Interaction.MsgBox($"发生错误: {ex.Message}", MsgBoxStyle.OkOnly, "提示");
            }

        }
        public void DisplaySequenceInfo()
        {
            executor.MainView.TestLog += "测试序列信息:\r\n";
            executor.MainView.TestLog += $"----------------------------------------\r\n";
            executor.MainView.TestLog += $"平台: {sequence.Platform}\r\n";
            executor.MainView.TestLog += $"项目: {sequence.Project}\r\n";
            executor.MainView.TestLog += $"版本: {sequence.Version}\r\n";
            executor.MainView.TestLog += $"出口项数量: {sequence.NumExitItems}\r\n";
            executor.MainView.TestLog += $"是否扫描: {sequence.ScanMode}\r\n";
            executor.MainView.TestLog += $"----------------------------------------\r\n";
            executor.MainView.TestLog += $"\r\n测试步骤总数: {sequence.TestItems.Count}\r\n";
        }

        static bool ExecuteTestSequence(ITestExecutor executor, System.Collections.Generic.List<TestItem> testItems)
        {
            Trace.WriteLine("\n开始执行测试序列...\n");

            foreach (var item in testItems)
            {
                if (!item.IsEnable)
                {
                    Trace.WriteLine($"跳过禁用的测试步骤: {item.ID}");
                    Trace.WriteLine("----------------------------------------");
                    continue;
                }

                Trace.WriteLine($"执行测试步骤: {item.ID} (尝试次数: {item.TryTime})");

                if (string.IsNullOrEmpty(item.Function))
                {
                    Trace.WriteLine("没有指定功能，无法执行");
                    Trace.WriteLine("----------------------------------------");
                    return false;
                }

                try
                {
                    bool testResult = false;
                    for (int i = 0; i < item.TryTime; i++)
                    {
                        testResult = executor.ExecuteFunction(item.Function, item.Parameters);
                        if (testResult)
                        {
                            break;
                        }
                    }

                    if (!testResult)
                        return false;

                    Trace.WriteLine($"测试步骤 {item.ID} 执行完成");
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"测试步骤 {item.ID} 执行失败: {ex.Message}");
                    return false;
                }

                Trace.WriteLine("----------------------------------------");
            }

            Trace.WriteLine("\n测试序列执行完毕");
            return true;

        }


        public void InitSystem()
        {
            try
            {

                string xmlFilePath = "test_sequence.xml";
                var xmlService = new XmlSequenceService();
                sequence = xmlService.ReadXmlSequence(xmlFilePath);

                executor = TestExecutorFactory.CreateExecutor(sequence.Project);
                Trace.WriteLine($"\n使用执行器: {executor.GetType().Name}");

                executor.MainView = myView;
                executor.MainView.Time = " 0 S";
                myView.IsTextBoxVisible = sequence.ScanMode;


                string INIPath = Convert.ToString(System.AppDomain.CurrentDomain.BaseDirectory) + "Config.ini";

                string configKey = "Port" + Index;
                DevicePort = IniDeal.INIRead("Config", "configKey", INIPath);
                if (DevicePort == null)
                {
                    DevicePort = "port1";
                }
                executor.MainView.DevicePort = DevicePort;
                loadTestCount();

                DownloadTimer.Elapsed += new System.Timers.ElapsedEventHandler(TimerExecute);
                DownloadTimer.Enabled = true;
                DownloadTimer.AutoReset = true;
                DownloadTimer.Stop();

            }

            catch (Exception ex)
            {
                {
                    throw new Exception(ex.Message);
                }
            }
        }

        private void loadTestCount()
        {
            string INIPath = Convert.ToString(System.AppDomain.CurrentDomain.BaseDirectory) + "Config.ini";


            string PassCount = IniDeal.INIRead("TestCount", "Pass", INIPath);

            string FailCount = IniDeal.INIRead("TestCount", "Fail", INIPath);
            if (string.IsNullOrEmpty(PassCount))
            {
                PassCount = "0";
            }

            if (string.IsNullOrEmpty(FailCount))
            {
                FailCount = "0";
            }

            executor.MainView.PassCount = PassCount;

            executor.MainView.FailCount = FailCount;

            executor.MainView.TotalCount = Convert.ToString(Convert.ToInt16(PassCount) + Convert.ToInt16(FailCount));
        }

        private void updateTestCount(bool TestResult)
        {
            string INIPath = Convert.ToString(System.AppDomain.CurrentDomain.BaseDirectory) + "Config.ini";
            IniDeal iniDeal = new IniDeal();

            int PassCount = Convert.ToInt16(executor.MainView.PassCount);

            int FailCount = Convert.ToInt16(executor.MainView.FailCount);

            if (TestResult)
            {
                PassCount++;
            }
            else
            {
                FailCount++;
            }

            int totalCount = PassCount + FailCount;

            executor.MainView.PassCount = Convert.ToString(PassCount);

            executor.MainView.FailCount = Convert.ToString(FailCount);

            executor.MainView.TotalCount = Convert.ToString(totalCount);

            IniDeal.INIWrite("TestCount", "Pass", executor.MainView.PassCount, INIPath);
            IniDeal.INIWrite("TestCount", "Fail", executor.MainView.FailCount, INIPath);
        }
        private void updateTestStatus(TEST_STATUS status)
        {
            switch (status)
            {
                case TEST_STATUS.TEST_READY:
                    executor.MainView.Background = "#CECECE";
                    break;
                case TEST_STATUS.TEST_WAITDUT:
                    executor.MainView.Background = "#CECECE";

                    break;
                case TEST_STATUS.TEST_RUNNING:
                    executor.MainView.Background = "#4169E1";
                    break;
                case TEST_STATUS.TEST_FINISH:
                    DownloadTimer.Stop();
                    MeshDeal myMeshDeal = new MeshDeal();
                    string returnStr = "";
                    if (finalResult)
                    {
                        executor.MainView.Background = "#58DC6A";
                        myMeshDeal.TestResultUpdater(finalResult, executor.MainView.ScanContent, "0", ref returnStr);
                    }
                    else
                    {

                        executor.MainView.Background = "#E4080A";
                        myMeshDeal.TestResultUpdater(finalResult, executor.MainView.ScanContent, "FD00", ref returnStr, "Download Fail");
                    }




                    updateTestCount(finalResult);
                    executor.MainView.TestLog += "*---------------------------------------------*\r\n";
                    executor.MainView.TestLog += string.Format("-----********* Test Result: {0} ********-----\r\n ", finalResult ? "Success" : "Fail");
                    break;
            }

        }

        public void TimerExecute(object sender, System.Timers.ElapsedEventArgs e)
        {
            DownloadTimer.Stop();
            int temp = Convert.ToInt16(executor.MainView.Time.Replace("S", ""));
            temp++;
            executor.MainView.Time = string.Format(" {0} S", temp);
            DownloadTimer.Start();
        }
    }
}
