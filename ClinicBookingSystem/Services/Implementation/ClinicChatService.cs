using ClinicBookingSystem.ModelVM.ChatVM;
using ClinicBookingSystem.Services;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace ClinicBookingSystem.Services.Implementation
{
    public class ClinicChatService : IClinicChatService
    {

        private const string FallbackReply =
            "معلش، الخدمة مش متاحة دلوقتي — جرّب تاني بعد شوية، أو تصفح الدكاترة من صفحة الدكاترة.";

      
        private const string DefaultModel = "nvidia/nemotron-3.5-lightning:free";

        private readonly IDoctorService _doctorService;
        private readonly IAvailabilitySlotService _slotService;
        private readonly HttpClient _http;
        private readonly IConfiguration _config;

        public ClinicChatService(
            IDoctorService doctorService,
            IAvailabilitySlotService slotService,
            HttpClient http,
            IConfiguration config)
        {
            _doctorService = doctorService;
            _slotService = slotService;
            _http = http;
            _config = config;
        }

        public async Task<string> AskAsync(string message, List<ChatMessage> history)
        {
           
            string? apiKey = _config["OpenRouter:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return FallbackReply;

            string model = _config["OpenRouter:Model"];
            if (string.IsNullOrWhiteSpace(model))
                model = DefaultModel;

            // 2) بيانات العيادة من الداتابيز (دكاترة + مواعيد)
            string context;
            try
            {
                context = await BuildClinicContextAsync();
            }
            catch
            {
                return FallbackReply;
            }

            // 3) البرومبت: القواعد + البيانات + الكلام اللي فات + السؤال
            string prompt = BuildPrompt(message, history, context);

            // 4) ابعت لـ OpenRouter — رسالة واحدة بس، والمحادثة كلها جواها كنص.
            //    شكل الطلب (OpenAI-style): model + messages + temperature.
            var request = new
            {
                model = model,
                messages = new[]
                {
                    new { role = "user", content = prompt }
                },
                temperature = 0.3
            };

            using var httpRequest = new HttpRequestMessage(
                HttpMethod.Post,
                "https://openrouter.ai/api/v1/chat/completions");
            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            httpRequest.Content = JsonContent.Create(request);

            // 5) اقرأ الرد — وأي مشكلة في النص نعتذر بدل ما نوقّع الصفحة
            try
            {
                var response = await _http.SendAsync(httpRequest);
                if (!response.IsSuccessStatusCode)
                    return FallbackReply;

                string json = await response.Content.ReadAsStringAsync();
                string? reply = GetReplyText(json);
                if (string.IsNullOrWhiteSpace(reply))
                    return FallbackReply;
                return reply.Trim();
            }
            catch
            {
                return FallbackReply;
            }
        }

        // بيانات العيادة كنص عربي: التخصصات + كل دكتور شغال ومواعيده الشغالة.
        // دي الحتة اللي بتمنع الموديل يألف — هو مش بيعرف عن العيادة
        // غير اللي مكتوب في النص ده.
        private async Task<string> BuildClinicContextAsync()
        {
            var doctors = await _doctorService.GetAll();

            // الدكاترة الشغالين بس
            var activeDoctors = doctors.Where(d => d.IsActive).ToList();

            // التخصصات من غير تكرار، مرتبة أبجديًا
            var specialtyNames = activeDoctors
                .Where(d => !string.IsNullOrWhiteSpace(d.SpecialtyName))
                .Select(d => d.SpecialtyName!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s)
                .ToList();

            string text = "بيانات عيادة ClinicCare — دي المعلومات الوحيدة المسموح تجاوب منها:\n";
            text += "التخصصات المتاحة: " + string.Join("، ", specialtyNames) + "\n";
            text += "الدكاترة:\n";

            foreach (var d in activeDoctors)
            {
                text += "- د. " + d.FullName + " (" + d.SpecialtyName + ")";
                text += " — مدة الكشف " + d.ConsultationDurationMinutes + " دقيقة";
                if (!string.IsNullOrWhiteSpace(d.Bio))
                    text += " — نبذة: " + d.Bio;

                // مواعيد الدكتور الشغالة بس، مرتبة باليوم ثم الساعة
                var slots = await _slotService.GetByDoctorIdAsync(d.Id);
                var times = slots
                    .Where(s => s.IsActive)
                    .OrderBy(s => s.DayOfWeek)
                    .ThenBy(s => s.StartTime)
                    .Select(s => ArabicDay(s.DayOfWeek) + " " +
                                 s.StartTime.ToString(@"hh\:mm") + "-" +
                                 s.EndTime.ToString(@"hh\:mm"))
                    .ToList();

                if (times.Count > 0)
                    text += " — مواعيده: " + string.Join("، ", times);
                else
                    text += " — لا توجد مواعيد مسجلة حاليًا";
                text += "\n";
            }

            text += "الحجز: من صفحة حجز ميعاد بعد اختيار الدكتور. الإلغاء أو التعديل: من صفحة (حجوزاتي) بعد تسجيل الدخول.\n";
            return text;
        }

        // البرومبت كله: القواعد + البيانات + الكلام اللي فات + السؤال الجديد.
        private static string BuildPrompt(string message, List<ChatMessage> history, string context)
        {
            string prompt = "أنت مساعد عيادة ClinicCare. جاوب على أسئلة المرضى عن العيادة وعن الأمراض والصحة العامة، بنفس لغة سؤالهم (العربي افتراضيًا).\n\n";
            prompt += context + "\n";
            prompt += "القواعد:\n";
            prompt += "1. أسئلة العيادة (الدكاترة، التخصصات، المواعيد، الحجز، الإلغاء): جاوب من بيانات العيادة اللي فوق بس. لو السؤال عن حاجة مش في البيانات (عنوان، تليفون، أسعار) قول (المعلومة دي مش متاحة عندي) ومتألفش.\n";
            prompt += "2. أسئلة الأمراض والصحة: جاوب من معلوماتك العامة — اشرح المرض وأعراضه الشائعة وأسبابه والوقاية منه وإمتى لازم دكتور. ولو المريض وصف أعراضه هو، اشرح بشكل عام الأعراض دي ممكن تدل على إيه، واقترح التخصص المناسب من تخصصات العيادة اللي فوق مع دكاترته، واعرض تساعده يحجز. وممنوع توصف دواء معين أو جرعة. واختم إجابات الصحة بجملة إن دي معلومات عامة للتوعية مش تشخيص، والتشخيص لازم يكون من دكتور.\n";
            prompt += "3. لو عايز يحجز، وجهه لصفحة الحجز واذكر اسم الدكتور. لو عايز يلغي أو يعدّل ميعاد، قوله يدخل على (حجوزاتي) من حسابه بعد تسجيل الدخول.\n";
            prompt += "4. خليك مختصر وواضح: جملتين تلاتة بالكتير في العادة، وشرح المرض ممكن يوصل 3-4 جمل قصيرة، وبأسلوب ودود.\n";
            prompt += "5. لو السؤال مش عن العيادة أو الصحة أصلًا، اعتذر بلطف وقول إنك مساعد العيادة بس.\n\n";

            // الكلام اللي فات — آخر 6 رسايل بس عشان البرومبت ميتقلش،
            // وبيتبعت كنص عادي (المريض: ... / المساعد: ...) مش أدوار منفصلة.
            if (history != null && history.Count > 0)
            {
                prompt += "الكلام اللي فات بينك وبين المريض:\n";
                foreach (var m in history.Where(m => !string.IsNullOrWhiteSpace(m.Text)).TakeLast(6))
                {
                    if (m.Role == "assistant")
                        prompt += "المساعد: " + m.Text.Trim() + "\n";
                    else
                        prompt += "المريض: " + m.Text.Trim() + "\n";
                }
                prompt += "\n";
            }

            prompt += "سؤال المريض الجديد: " + message;
            return prompt;
        }

        // رد OpenRouter بييجي JSON شكله:
        // { "choices": [ { "message": { "content": "..." } } ] }
        // فبنمشي فيه خطوة خطوة لحد ما نوصل للـ content.
        private static string? GetReplyText(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                var firstChoice = root.GetProperty("choices")[0];
                var message = firstChoice.GetProperty("message");
                return message.GetProperty("content").GetString();
            }
            catch
            {
                return null;
            }
        }

        // DayOfWeek: Sunday = 0 ... Saturday = 6 — فالمصفوفة مترتبة على الأساس ده.
        private static string ArabicDay(DayOfWeek day)
        {
            string[] days = { "الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت" };
            return days[(int)day];
        }
    }
}
