using Newtonsoft.Json;
using System.Collections.Generic;
using System.Linq;

namespace NewPrintAssistant
{
    public sealed class ExternalPrintRequest
    {
        public string BillType { get; set; }
        public string ReportName { get; set; }
        public string PrintStyleId { get; set; }
        public Dictionary<string, string> Header { get; set; }
        public Dictionary<string, string> HeaderLabels { get; set; }
        public List<Dictionary<string, string>> Details { get; set; }
        public Dictionary<string, string> DetailLabels { get; set; }
    }

    internal static class PrintPayloadBuilder
    {
        public static string Build(ExternalPrintRequest request)
        {
            request = request ?? new ExternalPrintRequest();
            var header = request.Header ?? new Dictionary<string, string>();
            var details = request.Details ?? new List<Dictionary<string, string>>();
            var headerLabels = request.HeaderLabels ?? new Dictionary<string, string>();
            var detailLabels = request.DetailLabels ?? new Dictionary<string, string>();

            var masterFields = header.Select(pair => new
            {
                name = LabelFor(headerLabels, pair.Key),
                dataField = pair.Key,
                value = pair.Value ?? string.Empty,
                hasValue = "true",
                isFooter = "false"
            }).ToList();

            List<string> detailFieldIds = detailLabels.Keys.ToList();
            foreach (Dictionary<string, string> row in details)
            {
                if (row == null)
                    continue;
                foreach (string fieldId in row.Keys)
                {
                    if (!detailFieldIds.Contains(fieldId))
                        detailFieldIds.Add(fieldId);
                }
            }

            var detailFields = detailFieldIds.Select(fieldId => new
            {
                name = LabelFor(detailLabels, fieldId),
                caption = LabelFor(detailLabels, fieldId),
                dataField = fieldId,
                size = "0",
                columnWidth = "80",
                headerAlign = string.Empty,
                textAlign = string.Empty,
                footer = string.Empty,
                replaceText = string.Empty,
                groupName = string.Empty
            }).ToList();

            var itemList = details.Where(row => row != null).Select(row =>
            {
                var item = new Dictionary<string, object>();
                foreach (string fieldId in detailFieldIds)
                    item[fieldId] = row.ContainsKey(fieldId) ? (object)(row[fieldId] ?? string.Empty) : string.Empty;
                return item;
            }).ToList();

            var payload = new
            {
                reportName = request.ReportName ?? string.Empty,
                reportNumber = "-1",
                masterFields = masterFields,
                detailFields = detailFields,
                detailDataUrl = "http://",
                detailData = new
                {
                    itemCount = itemList.Count.ToString(),
                    itemList = itemList
                },
                rowNoExpr = string.Empty
            };
            return JsonConvert.SerializeObject(payload, Formatting.Indented);
        }

        private static string LabelFor(Dictionary<string, string> labels, string fieldId)
        {
            string label;
            return labels.TryGetValue(fieldId, out label) && !string.IsNullOrWhiteSpace(label)
                ? label
                : fieldId;
        }
    }
}
