using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ApplyingTriggersDemo.Instance;
using ApplyingTriggersDemo.Models;
using ApplyingTriggersDemo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace ApplyingTriggersDemo.Controllers
{
    public class StudentsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;

        public StudentsController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        // GET: Students
        public async Task<IActionResult> Index()
        {
            return View(await _context.Students.ToListAsync());
        }

        // Notify: Fee Pending
        public IActionResult NotifyFeePendingEmail(int id)
        {
            IFeeNotifier notifier = new Services.EmailNotifier(_context); //invoking the derived class constructor
            string result = notifier.NotifyFees(id);
            ViewBag.AlertMessage = result;
            return View("NotifyFeesEmail");
        }

        public IActionResult NotifyFeePendingSMS(int id)
        {
            IFeeNotifier notifier = new Services.SMSNotifier(_context); //invoking the derived class constructor
            string result = notifier.NotifyFees(id);
            ViewBag.AlertMessage = result;
            return View("NotifyFeesSMS");
        }

        // GET: Students/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var student = await _context.Students
                .FirstOrDefaultAsync(m => m.StudentId == id);
            if (student == null)
            {
                return NotFound();
            }

            return View(student);
        }

        // GET: Students/Create
        [Authorize]
        public IActionResult Create()
        {
            //uses viewmodel to pass list of courses view
            //it is better than using view data
            var model = new StudentCreateViewModel
            {
                Courses = _context.CourseDetails.Select(c => new SelectListItem
                {
                    Value = c.CourseCode,
                    Text = c.CourseName
                }).ToList()
            };
            return View(model);

            //refactoring for using ViewModel
            //ViewData["CourseCode"] = new SelectList(_context.CourseDetails, "CourseCode", "CourseCode");
            //return View();
        }

        // POST: Students/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        //[HttpPost]
        //[ValidateAntiForgeryToken]
        //public async Task<IActionResult> Create([Bind("StudentId,FirstName,LastName,CourseCode,Email,Phone,FeePending")] Student student)
        //{
        //    if (ModelState.IsValid)
        //    {
        //        _context.Add(student);
        //        await _context.SaveChangesAsync();
        //        return RedirectToAction(nameof(Index));
        //    }
        //    return View(student);
        //}

        //Post: Student/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(StudentCreateViewModel model)
        {
            if (!ModelState.IsValid)
            {
                model.Courses = _context.CourseDetails
                   .Select(c => new SelectListItem
                   {
                       Value = c.CourseCode,
                       Text = c.CourseName
                   }).ToList();

                return View(model);
            }
            //if is valid

            if (model.Photo != null)
            {
                // 1️. Check if file is empty
                if (model.Photo.Length == 0)
                {
                    ModelState.AddModelError("photo", "The file is empty.");
                    return View(model);
                }

                // 2️. Check file size (max 50 MB)
                long maxFileSize = 50 * 1024 * 1024; // 50 MB in bytes
                if (model.Photo.Length > maxFileSize)
                {
                    ModelState.AddModelError("photo", "File size exceeds 50 MB limit.");
                    return View(model);
                }

                // 3️. Check file type (must be an image)
                var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif" };
                var fileExtension = Path.GetExtension(model.Photo.FileName).ToLowerInvariant();

                if (string.IsNullOrEmpty(fileExtension) || !allowedExtensions.Contains(fileExtension))
                {
                    ModelState.AddModelError("photo", "Invalid file type. Only image files are allowed.");
                    return View(model);
                }

                // 4️. Prevent duplicate filenames
                string uploadsFolder = Path.Combine(_env.WebRootPath, "studentphotos");
                Directory.CreateDirectory(uploadsFolder);

                string fileNameWithoutExt = Path.GetFileNameWithoutExtension(model.Photo.FileName);
                string safeFileName = fileNameWithoutExt + fileExtension;
                string filePath = Path.Combine(uploadsFolder, safeFileName);
                int counter = 1;

                while (System.IO.File.Exists(filePath))
                {
                    safeFileName = $"{fileNameWithoutExt}_{counter}{fileExtension}";
                    filePath = Path.Combine(uploadsFolder, safeFileName);
                    counter++;
                }

                // Save file to wwwroot/studentphotos
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await model.Photo.CopyToAsync(stream);
                }
            }


            var courseFee = await _context.CourseDetails
                .Where(c => c.CourseCode == model.CourseCode)
                .Select(c => c.Price)
                .FirstOrDefaultAsync();

            var student = new Student
            {
                StudentId = model.StudentId,
                FirstName = model.FirstName,
                LastName = model.LastName,
                CourseCode = model.CourseCode,
                Email = model.Email,
                Phone = model.Phone,
                FeePending = courseFee,
                PhotoPath = model.Photo != null ? Path.Combine("studentphotos", Path.GetFileName(model.Photo.FileName)) : null
            };

            _context.Add(student);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        public IActionResult GetCourseFee(string courseCode)
        {
            var price = _context.CourseDetails
                .Where(c => c.CourseCode == courseCode)
                .Select(c => c.Price)
                .FirstOrDefault();
            return Json(price);

        }

        // GET: Students/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var student = await _context.Students.FindAsync(id);

            if (student == null)
            {
                return NotFound();
            }

            var model = new StudentEditView
            {
                StudentId = student.StudentId,
                FirstName = student.FirstName,
                LastName = student.LastName,
                CourseCode = student.CourseCode,
                Email = student.Email,
                Phone = student.Phone,

                Courses = GetCourses()
            };

            return View(model);
        }
        private List<SelectListItem> GetCourses()
        {
            return _context.CourseDetails.Select(c => new SelectListItem
            {
                Value = c.CourseCode,
                Text = c.CourseName
            }).ToList();
        }

        // POST: Students/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, StudentEditView model)
        {
            if (id != model.StudentId)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                model.Courses = _context.CourseDetails.Select(c => new SelectListItem
                {
                    Value = c.CourseCode,
                    Text = c.CourseName
                }).ToList();

                return View(model);
            }

            var student = await _context.Students.FindAsync(id);

            if (student == null)
            {
                return NotFound();
            }

            // Update normal fields
            student.FirstName = model.FirstName;
            student.LastName = model.LastName;
            student.CourseCode = model.CourseCode;
            student.Email = model.Email;
            student.Phone = model.Phone;

            // Handle photo upload
            if (model.Photo != null)
            {
                // Validate file size
                long maxFileSize = 50 * 1024 * 1024;

                if (model.Photo.Length > maxFileSize)
                {
                    ModelState.AddModelError("Photo", "File size exceeds 50MB.");

                    model.Courses = _context.CourseDetails.Select(c => new SelectListItem
                    {
                        Value = c.CourseCode,
                        Text = c.CourseName
                    }).ToList();

                    return View(model);
                }

                // Validate extension
                var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif" };

                var extension = Path.GetExtension(model.Photo.FileName).ToLower();

                if (!allowedExtensions.Contains(extension))
                {
                    ModelState.AddModelError("Photo", "Only image files are allowed.");

                    model.Courses = _context.CourseDetails.Select(c => new SelectListItem
                    {
                        Value = c.CourseCode,
                        Text = c.CourseName
                    }).ToList();

                    return View(model);
                }

                // Save file
                string uploadsFolder = Path.Combine(_env.WebRootPath, "studentphotos");

                Directory.CreateDirectory(uploadsFolder);

                string fileName = Guid.NewGuid().ToString() + extension;

                string filePath = Path.Combine(uploadsFolder, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await model.Photo.CopyToAsync(stream);
                }

                // Update photo path
                student.PhotoPath = Path.Combine("studentphotos", fileName);
            }

            try
            {
                _context.Update(student);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!StudentExists(student.StudentId))
                {
                    return NotFound();
                }

                throw;
            }

            return RedirectToAction(nameof(Index));
        }


        // GET: Students/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var student = await _context.Students
                .FirstOrDefaultAsync(m => m.StudentId == id);
            if (student == null)
            {
                return NotFound();
            }

            return View(student);
        }

        // POST: Students/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var student = await _context.Students.FindAsync(id);
            if (student != null)
            {
                _context.Students.Remove(student);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool StudentExists(int id)
        {
            return _context.Students.Any(e => e.StudentId == id);
        }
    }
}
