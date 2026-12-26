#nullable enable

using LibreHardwareMonitor.Hardware;
using System;
using System.Diagnostics;
using System.Linq;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;

namespace DTToolKit.Services
{
    public sealed class HardwareTelemetrySnapshot
    {
        public double? CpuTempC { get; init; }
        public double? CpuLoadPercent { get; init; }
        public double? GpuTempC { get; init; }
        public double? GpuLoadPercent { get; init; }
        public double MemoryUsedGb { get; init; }
        public double MemoryTotalGb { get; init; }
        public int MemoryUsagePercent { get; init; }
        public int? CpuFanRpm { get; init; }
    }

    public sealed class RealtimeHardwareMonitorService : IDisposable
    {
        private readonly Computer _computer;
        private PerformanceCounter? _cpuCounter;
        private bool _disposed;

        public RealtimeHardwareMonitorService()
        {
            _computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsMotherboardEnabled = true,
                IsControllerEnabled = true
            };
            try
            {
                _computer.Open();
            }
            catch { }

            try
            {
                _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                _ = _cpuCounter.NextValue();
            }
            catch
            {
                _cpuCounter = null;
            }
        }

        public HardwareTelemetrySnapshot Sample()
        {
            double? hottestCore = null, package = null;
            double? cpuLoad = null;
            double? gpuTemp = null;
            double? gpuLoad = null;
            int? fanRpm = null;

            foreach (var hw in _computer.Hardware)
            {
                try
                {
                    hw.Update();
                    foreach (var sub in hw.SubHardware)
                    {
                        sub.Update();
                    }

                    if (hw.HardwareType == HardwareType.Cpu)
                    {
                        foreach (var sensor in hw.Sensors)
                        {
                            if (sensor.SensorType != SensorType.Temperature ||
                                sensor.Value is not float value || !ValidTemperature(value)) continue;

                            string name = sensor.Name;
                            if (name.StartsWith("CPU Core #", StringComparison.OrdinalIgnoreCase) ||
                                name.Equals("Core Max", StringComparison.OrdinalIgnoreCase))
                                hottestCore = Math.Max(hottestCore ?? value, value);
                            else if (name.Contains("Package", StringComparison.OrdinalIgnoreCase) ||
                                     name.Contains("Tdie", StringComparison.OrdinalIgnoreCase))
                                package = Math.Max(package ?? value, value);
                        }

                        var totalLoad = hw.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Load && s.Name.Contains("Total", StringComparison.OrdinalIgnoreCase) && s.Value.HasValue);
                        if (totalLoad?.Value is float cl) cpuLoad = Math.Clamp(Math.Round(cl, 0), 0, 100);
                    }
                    else if (hw.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
                    {
                        var gt = hw.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Temperature && s.Value.HasValue);
                        if (gt?.Value is float gtv) gpuTemp = Math.Round(gtv, 0);

                        var gl = hw.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Load && s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase) && s.Value.HasValue)
                              ?? hw.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Load && s.Value.HasValue);
                        if (gl?.Value is float glv) gpuLoad = Math.Clamp(Math.Round(glv, 0), 0, 100);
                    }
                    else if (hw.HardwareType is HardwareType.Motherboard or HardwareType.SuperIO)
                    {
                        var fan = hw.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Fan && s.Value is > 0)
                               ?? hw.SubHardware.SelectMany(sh => sh.Sensors).FirstOrDefault(s => s.SensorType == SensorType.Fan && s.Value is > 0);
                        if (fan?.Value is float fv) fanRpm = (int)Math.Round(fv);
                    }
                }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }
            }

            double? cpuTemp = ReadCoreTemp() ?? hottestCore ?? package;

            if (!cpuLoad.HasValue && _cpuCounter != null)
            {
                try { cpuLoad = Math.Clamp(Math.Round(_cpuCounter.NextValue(), 0), 0, 100); } catch { }
            }

            var (usedGb, totalGb, memPct) = ReadMemory();
            return new HardwareTelemetrySnapshot
            {
                CpuTempC = cpuTemp,
                CpuLoadPercent = cpuLoad,
                GpuTempC = gpuTemp,
                GpuLoadPercent = gpuLoad,
                MemoryUsedGb = usedGb,
                MemoryTotalGb = totalGb,
                MemoryUsagePercent = memPct,
                CpuFanRpm = fanRpm
            };
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        private static (double UsedGb, double TotalGb, int Pct) ReadMemory()
        {
            var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
            if (GlobalMemoryStatusEx(ref mem) && mem.ullTotalPhys > 0)
            {
                double totalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                double usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
                return (Math.Round(usedGb, 1), Math.Round(totalGb, 0), (int)mem.dwMemoryLoad);
            }
            return (0, 0, 0);
        }

        private static bool ValidTemperature(double c) => c is > 0 and < 130;

        // Core Temp SDK, CoreTempSharedDataEx (4-byte packing).
        // https://www.alcpu.com/CoreTemp/developers.html
        private static double? ReadCoreTemp()
        {
            const int counts = (256 + 128) * sizeof(uint); // load and TjMax arrays
            const int temps = counts + 2 * sizeof(uint);
            const int flags = temps + (256 + 4) * sizeof(float) + 100;
            try
            {
                // Reopen each sample so closing Core Temp cannot leave stale readings.
                using var map = MemoryMappedFile.OpenExisting("CoreTempMappingObjectEx", MemoryMappedFileRights.Read);
                using var view = map.CreateViewAccessor(0, flags + 8, MemoryMappedFileAccess.Read);
                int cores = view.ReadInt32(counts);
                int cpus = view.ReadInt32(counts + 4);
                if (cores is < 1 or > 256 || cpus is < 1 or > 128 || cores * cpus > 256 ||
                    view.ReadInt32(flags + 4) < 2 || view.ReadByte(flags + 1) != 0)
                    return null; // Distance to TjMax is not an absolute temperature.

                bool fahrenheit = view.ReadByte(flags) != 0;
                double? hottest = null;
                for (int i = 0; i < cores * cpus; i++)
                {
                    double c = view.ReadSingle(temps + i * sizeof(float));
                    if (fahrenheit) c = (c - 32) / 1.8;
                    if (ValidTemperature(c)) hottest = Math.Max(hottest ?? c, c);
                }
                return hottest;
            }
            catch (System.IO.IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _computer.Close(); } catch { }
            _cpuCounter?.Dispose();
            _cpuCounter = null;
        }
    }
}
